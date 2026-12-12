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
    $input=@{clientRequestId=[guid]::NewGuid();tariffId=$tariff;origin=$origin;destination=$destination;pickupDate=$pickup;deliveryDate=$delivery;weightKg=100;volumeM3=1;description='TEST';clientReference='TEST';amount=1}
    $r=Post '/api/quotes/requests' $input $a;Check $r 201 'Create request';$id=($r.Content|ConvertFrom-Json).id
    Check (Post '/api/quotes/requests' $input $a) 200 'Idempotent request'
    $q=List '/api/quotes/requests' $a|Where-Object id -eq $id
    if($q.amount -ne 100){throw 'Wrong server-side snapshot'}; 'PASS: Ignore client price'
    if((List '/api/quotes/requests' $b|Where-Object id -eq $id)){throw 'Cross-tenant request disclosure'}
    $edit=@{id=$id;version=1;details=$input}
    Check (Post '/api/quotes/requests-edit' $edit $b) 404 'Cross-tenant edit denied'
    $input.description='TEST edited';$edit.details=$input
    Check (Post '/api/quotes/requests-edit' $edit $a) 204 'Edit pending request'
    Check (Post '/api/quotes/requests-edit' $edit $a) 409 'Stale version rejected'
    $review=@{id=$id;version=2;decision='approve';vehicleTypeId=$type;amount=120;currency='PEN';conditions='TEST';offerValidUntil=$pickup;note='TEST'}
    Check (Post '/api/quotes/requests-review' $review $a) 403 'Customer cannot approve'
    Check (Post '/api/quotes/requests-review' $review $ops) 204 'Commercial approval'
    Check (Post '/api/quotes/requests-convert' @{id=$id;version=3} $ops) 409 'Cannot convert before acceptance'
    Check (Post '/api/quotes/requests-accept' @{id=$id;version=3} $b) 404 'Cross-tenant accept denied'
    Check (Post '/api/quotes/requests-accept' @{id=$id;version=3} $a) 204 'Accept offer'
    $input.clientRequestId=[guid]::NewGuid();$input.tariffId=$null
    $r=Post '/api/quotes/requests' $input $a;Check $r 201 'Competing request';$id2=($r.Content|ConvertFrom-Json).id
    $review.id=$id2;$review.version=1
    Check (Post '/api/quotes/requests-review' $review $ops) 204 'Approve competing request'
    Check (Post '/api/quotes/requests-accept' @{id=$id2;version=2} $a) 204 'Accept competing request'
    Check (Post '/api/quotes/requests-convert' @{id=$id;version=4} $a) 403 'Customer cannot convert'
    $r=Post '/api/quotes/requests-convert' @{id=$id;version=4} $ops;Check $r 201 'Create order';$code=($r.Content|ConvertFrom-Json).code
    $r=Post '/api/quotes/requests-convert' @{id=$id;version=4} $ops;Check $r 200 'Idempotent conversion';if(($r.Content|ConvertFrom-Json).code -ne $code){throw 'Duplicate code'}
    Check (Post '/api/quotes/requests-convert' @{id=$id2;version=3} $ops) 409 'Reject double reservation'
    $o=List '/api/quotes/orders' $a|Where-Object origin -eq $origin
    if(@($o).Count -ne 1 -or $o.amount -ne 120){throw 'Wrong order snapshot'}
    if((List '/api/quotes/orders' $b|Where-Object id -eq $o.id)){throw 'Cross-tenant order disclosure'}
    $details=@{id=$o.id;version=1;description='TEST';clientReference='TEST';purchaseOrder='TEST';guideReference='TEST';sender='TEST';pickupAddress='TEST';recipient='TEST';deliveryAddress='TEST';packagesCount=2}
    Check (Post '/api/quotes/orders-edit' $details $a) 403 'Customer cannot directly edit order'
    Check (Post '/api/quotes/orders-edit' $details $ops) 204 'Edit operational details'
    Check (Post '/api/quotes/orders-edit' $details $ops) 409 'Stale order rejected'
    $o=List '/api/quotes/orders' $a|Where-Object id -eq $o.id
    if($o.packagesCount -ne 2 -or $o.amount -ne 120 -or $o.version -ne 2){throw 'Wrong persisted data'}
    'PASS: Approved price and operational detail preserved'
} finally { Post '/api/quotes/tariffs-retire' @{id=$tariff} $ops | Out-Null }
