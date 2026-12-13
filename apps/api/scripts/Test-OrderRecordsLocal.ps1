# Isolated development workflow integration checks. No production URLs or credentials.
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:3001'
$headers = @{Origin=$base;'X-TF-Request'='portal'}
$pw = $env:TF_DEV_FIXTURE_PASSWORD
if ([string]::IsNullOrWhiteSpace($pw)) { throw 'Set TF_DEV_FIXTURE_PASSWORD in the current session.' }
function Check($r,$code,$label) { if ($r.StatusCode -ne $code) { throw "$label expected $code got $($r.StatusCode)" }; "PASS: $label" }
function Login($email) {
    $r = Invoke-WebRequest "$base/api/auth/login" -Method POST -ContentType 'application/json' -Headers $headers -Body (@{email=$email;password=$pw}|ConvertTo-Json) -SessionVariable s -SkipHttpErrorCheck
    if ($r.StatusCode -ne 200) { throw 'Fixture login failed' }; return $s
}
function Post($route,$payload,$s) { Invoke-WebRequest "$base$route" -Method POST -ContentType 'application/json' -Headers $headers -Body ($payload|ConvertTo-Json -Depth 8 -Compress) -WebSession $s -SkipHttpErrorCheck }
function List($route,$s) { $r=Invoke-WebRequest "$base$route" -WebSession $s -SkipHttpErrorCheck; if($r.StatusCode -ne 200){throw "List failed: $route"}; ($r.Content|ConvertFrom-Json).items }
$ops=Login 'operations@example.invalid'; $a=Login 'client-a@example.invalid'; $b=Login 'client-b@example.invalid'
$tag=[guid]::NewGuid().ToString('N').Substring(0,8).ToUpper()
$origin="TEST-$tag ORIGEN";$destination="TEST-$tag DESTINO"
$today=[datetime]::UtcNow.AddHours(-5).ToString('yyyy-MM-dd')
$pickup=[datetime]::UtcNow.AddHours(-5).AddDays(2).ToString('yyyy-MM-dd')
$delivery=[datetime]::UtcNow.AddHours(-5).AddDays(3).ToString('yyyy-MM-dd')
$r=Post '/api/fleet/types' @{name="TEST-WF-$tag";maxWeightKg=10000;maxVolumeM3=50} $ops;Check $r 201 'Test type';$type=($r.Content|ConvertFrom-Json).id
$r=Post '/api/fleet/vehicles' @{typeId=$type;plate="W$tag"} $ops;Check $r 201 'Test unit'
$r=Post '/api/quotes/tariffs' @{origin=$origin;destination=$destination;vehicleTypeId=$type;amount=100;currency='PEN';validFrom=$today;validUntil=$delivery;conditions='TEST LOCAL'} $ops;Check $r 201 'Test tariff';$tariff=($r.Content|ConvertFrom-Json).id
try {
    $payload=@{clientRequestId=[guid]::NewGuid();origin=$origin;destination=$destination;pickupDate=$pickup;deliveryDate=$delivery;weightKg=100;volumeM3=1;description='TEST';clientReference='Original'}
    $r=Post '/api/quotes/requests' $payload $a; Check $r 201 'Create quote'; $id=($r.Content|ConvertFrom-Json).id
    Check (Post '/api/quotes/requests-review' @{id=$id;version=1;decision='approve';vehicleTypeId=$type;amount=120;currency='PEN';conditions='TEST';offerValidUntil=$pickup;note='TEST'} $ops) 204 'Approve quote'
    Check (Post '/api/quotes/requests-accept' @{id=$id;version=2} $a) 204 'Accept quote'
    $r=Post '/api/quotes/requests-convert' @{id=$id;version=3} $ops; Check $r 201 'Create order'
    $order=(List '/api/quotes/orders' $a | Where-Object origin -eq $origin).id
    if (!$order) { throw 'Missing order' }
    function Route($resource) { '/api/order-records/{0}?orderId={1}' -f $resource,$order }
    function Read($resource,$session) { Invoke-WebRequest "$base$(Route $resource)" -WebSession $session -SkipHttpErrorCheck }
    function PostRecord($resource,$payload,$session) { Post (Route $resource) $payload $session }
    Check (Invoke-WebRequest "$base$(Route changes)" -SkipHttpErrorCheck) 401 'Anonymous change list denied'
    Check (Read changes $b) 404 'Foreign company change list denied'
    $proposal=@{requestKey=[guid]::NewGuid();field='clientReference';proposedValue='Referencia corregida';message='Corrección de prueba'}
    Check (Invoke-WebRequest "$base$(Route changes)" -Method POST -ContentType 'application/json' -Headers @{Origin='https://example.invalid';'X-TF-Request'='portal'} -Body ($proposal|ConvertTo-Json) -WebSession $a -SkipHttpErrorCheck) 403 'Cross-origin write denied'
    Check (PostRecord changes $proposal $b) 404 'Foreign company change denied'
    $r=PostRecord changes $proposal $a; Check $r 201 'Request change'; $change=($r.Content|ConvertFrom-Json).id
    Check (PostRecord changes $proposal $a) 200 'Repeated request is idempotent'
    $proposal.requestKey=[guid]::NewGuid()
    Check (PostRecord changes $proposal $a) 409 'Only one open request for a field'
    Check (PostRecord changes-action @{id=$change;version=1;action='approve'} $a) 403 'Customer cannot approve'
    Check (PostRecord changes-action @{id=$change;version=1;action='ask';message='Confirma referencia'} $ops) 204 'Operations asks for more information'
    Check (PostRecord changes-action @{id=$change;version=2;action='approve'} $ops) 409 'Cannot approve before customer replies'
    Check (PostRecord changes-action @{id=$change;version=2;action='reply';message='Referencia confirmada'} $b) 404 'Foreign company cannot reply'
    Check (PostRecord changes-action @{id=$change;version=2;action='reply';message='Referencia confirmada'} $a) 204 'Customer replies'
    $operationsSessions=@($ops,(Login 'operations@example.invalid'))
    $approvalUrl="$base$(Route changes-action)"
    $approvalBody=@{id=$change;version=3;action='approve'}|ConvertTo-Json -Compress
    $outcomes=$operationsSessions | ForEach-Object -Parallel {
        (Invoke-WebRequest $using:approvalUrl -Method POST -ContentType 'application/json' -Headers $using:headers -Body $using:approvalBody -WebSession $_ -SkipHttpErrorCheck).StatusCode
    } -ThrottleLimit 2
    if (($outcomes|Sort-Object) -join ',' -ne '204,409') { throw "Unexpected concurrent responses: $outcomes" }
    'PASS: Simultaneous approvals change the order only once'
    Check (PostRecord changes-action @{id=$change;version=3;action='approve'} $ops) 409 'Stale approval rejected'
    $record=(List (Route changes) $a | Where-Object id -eq $change)
    $current=(List '/api/quotes/orders' $a | Where-Object id -eq $order)
    if ($record.state -ne 'approved' -or $record.events.Count -ne 4 -or $current.clientReference -ne $proposal.proposedValue -or $current.amount -ne 120) { throw 'Wrong change history or order data' }
    'PASS: Change history and approved value persisted'

    $pdf=Join-Path ([IO.Path]::GetTempPath()) "$tag.pdf"
    try {
        [IO.File]::WriteAllText($pdf,'Untrusted content')
        function Upload($visibility,$session) {
            Invoke-WebRequest "$base$(Route upload)" -Method POST -Headers $headers -Form @{category='guide';visibility=$visibility;file=(Get-Item -LiteralPath $pdf)} -WebSession $session -SkipHttpErrorCheck
        }
        Check (Upload client $ops) 400 'Forged file extension rejected'
        [IO.File]::WriteAllText($pdf,"%PDF-1.4`n% Local fixture`n%%EOF`n")
        Check (Upload client $a) 403 'Customer cannot upload'
        $r=Upload client $ops; Check $r 201 'PDF uploaded for review'; $doc=($r.Content|ConvertFrom-Json).id
        $received=(List (Route documents) $ops | Where-Object id -eq $doc)
        if ($received.state -ne 'quarantined' -or (List (Route documents) $a | Where-Object id -eq $doc)) { throw 'Review visibility wrong' }
        Check (PostRecord download-link @{id=$doc} $a) 404 'Awaiting-review file hidden from customer'
        Check (PostRecord documents-review @{id=$doc;version=$received.version;action='release'} $a) 403 'Customer cannot release'
        Check (PostRecord documents-review @{id=$doc;version=$received.version;action='release'} $ops) 204 'Operations releases PDF'
        Check (PostRecord documents-review @{id=$doc;version=$received.version;action='release'} $ops) 409 'Repeated release rejected'
        Check (Read documents $b) 404 'Foreign company has no document list'
        Check (PostRecord download-link @{id=$doc} $b) 404 'Foreign company has no download link'
        $r=PostRecord download-link @{id=$doc} $a; Check $r 200 'Customer gets temporary link'; $url=($r.Content|ConvertFrom-Json).url
        $download=Invoke-WebRequest "$base$url" -WebSession $a -SkipHttpErrorCheck
        Check $download 200 'Customer downloads reviewed PDF'
        if ($download.Headers.'Content-Disposition' -notlike 'attachment*' -or -not ([Text.Encoding]::UTF8.GetString($download.RawContentStream.ToArray()).StartsWith('%PDF-1.4'))) { throw 'Wrong download body or headers' }
        Check (Invoke-WebRequest "$base$url" -WebSession $b -SkipHttpErrorCheck) 404 'Forwarded development link denied'
        $r=Upload internal $ops; Check $r 201 'Upload internal PDF'; $internal=($r.Content|ConvertFrom-Json).id
        $row=List (Route documents) $ops | Where-Object id -eq $internal
        Check (PostRecord documents-review @{id=$internal;version=$row.version;action='release'} $ops) 204 'Release internally'
        Check (PostRecord download-link @{id=$internal} $a) 404 'Internal file remains private'
        Check (PostRecord documents-review @{id=$doc;version=$received.version+1;action='archive'} $ops) 204 'Archive document'
        Check (Invoke-WebRequest "$base$url" -WebSession $a -SkipHttpErrorCheck) 404 'Archived local link no longer works'
    } finally { if (Test-Path -LiteralPath $pdf) { Remove-Item -LiteralPath $pdf } }
} finally { Post '/api/quotes/tariffs-retire' @{id=$tariff} $ops | Out-Null }
