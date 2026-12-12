# Integration checks for Spot Quote. Uses fictitious parties and vehicles on localhost.
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:3001'
$headers = @{ Origin = $base; 'X-TF-Request' = 'portal' }
$password = $env:TF_DEV_FIXTURE_PASSWORD
if (!$password) { throw 'Set TF_DEV_FIXTURE_PASSWORD before running this script.' }

function Session { [Microsoft.PowerShell.Commands.WebRequestSession]::new() }
function Post($path, $body, $session) {
    Invoke-WebRequest "$base$path" -Method POST -ContentType 'application/json' -Headers $headers `
        -Body ($body | ConvertTo-Json -Depth 6 -Compress) -WebSession $session -SkipHttpErrorCheck -TimeoutSec 20
}
function Get-Local($path, $session) {
    Invoke-WebRequest "$base$path" -WebSession $session -SkipHttpErrorCheck -TimeoutSec 20
}
function Check($response, $status, $label) {
    if ($response.StatusCode -ne $status) { throw "$label expected $status, got $($response.StatusCode)." }
    Write-Host "PASS: $label"
}
function Data($response) { $response.Content | ConvertFrom-Json }
function Login($email, $session) {
    Check (Post '/api/auth/login' @{ email = $email; password = $password } $session) 200 "Fixture login $email"
}

$operations = Session; $operations2 = Session; $companyA = Session; $companyB = Session; $driver = Session
Login 'operations@example.invalid' $operations
Login 'operations@example.invalid' $operations2
Login 'client-a@example.invalid' $companyA
Login 'client-b@example.invalid' $companyB
$tag = [guid]::NewGuid().ToString('N').Substring(0, 8).ToUpperInvariant()
$day = [datetime]::UtcNow.AddHours(-5)
$today = $day.ToString('yyyy-MM-dd')
$tomorrow = $day.AddDays(1).ToString('yyyy-MM-dd')
$end = $day.AddDays(2).ToString('yyyy-MM-dd')
$origin = "LIMA TEST $tag"
$hub = "HUANCAYO TEST $tag"
$alternate = "JAUJA TEST $tag"

$r = Post '/api/fleet/types' @{ name = "TEST-SPOT-$tag"; maxWeightKg = 5000; maxVolumeM3 = 20 } $operations
Check $r 201 'Create type'; $type = (Data $r).id
$r = Post '/api/fleet/vehicles' @{ typeId = $type; plate = "S${tag}1" } $operations
Check $r 201 'Create the source vehicle'; $sourceVehicleId = (Data $r).id
$baseInput = @{ clientRequestId = [guid]::NewGuid(); origin = $origin; destination = $hub; pickupDate = $today; deliveryDate = $today; weightKg = 400; volumeM3 = 3; description = 'TEST pedido base' }
$r = Post '/api/quotes/requests' $baseInput $companyA
Check $r 201 'Create the source request'; $baseQuote = (Data $r).id
$baseOffer = @{ id = $baseQuote; version = 1; decision = 'approve'; vehicleTypeId = $type; amount = 200; currency = 'PEN'; conditions = 'TEST'; offerValidUntil = $today }
Check (Post '/api/quotes/requests-review' $baseOffer $operations) 204 'Approve source request'
Check (Post '/api/quotes/requests-accept' @{ id = $baseQuote; version = 2 } $companyA) 204 'Accept source request'
$r = Post '/api/quotes/requests-convert' @{ id = $baseQuote; version = 3 } $operations
Check $r 201 'Convert source request'
$sourceCode = (Data $r).code
$list = Get-Local '/api/quotes/orders' $operations
$source = (Data $list).items | Where-Object { $_.origin -eq $origin -and $_.destination -eq $hub }
if (!$source.id) { throw 'Missing source order.' }
Check (Post '/api/fleet/vehicles' @{ typeId = $type; plate = "S${tag}2" } $operations) 201 'Create another unit of the same model'

$publish = @{ sourceOrderId = $source.id; destination = $origin; availableFrom = $tomorrow; availableUntil = $end; expiresOn = $tomorrow; maxWeightKg = 500; maxVolumeM3 = 5 }
Check (Post '/api/quotes/spot-publish' $publish $companyA) 403 'Company cannot publish'
Check (Post '/api/quotes/spot-publish' $publish $operations) 409 'Unconfirmed source unavailable'
Check (Post '/api/drivers/prepare' @{ id = $source.id; version = 1 } $operations) 200 'Confirm source order'
Check (Post '/api/drivers/prepare' @{ id = $source.id; version = 2 } $operations) 200 'Schedule source pickup'
$invalid = $publish.Clone(); $invalid.availableFrom = $today
Check (Post '/api/quotes/spot-publish' $invalid $operations) 409 'Reject overlapping source window'
$r = Post '/api/quotes/spot-publish' $publish $operations
Check $r 201 'Publish the return trip'; $spot = (Data $r).id
Check (Post '/api/quotes/spot-publish' $publish $operations) 409 'Reject duplicate overlapping opportunity'
$publish.destination = $alternate
$r = Post '/api/quotes/spot-publish' $publish $operations
Check $r 201 'Publish another authorized destination'; $alternative = (Data $r).id
Check (Post '/api/quotes/spot-withdraw' @{ id = $alternative } $companyB) 403 'Company cannot withdraw opportunity'
Check (Get-Local '/api/quotes/spot-opportunities' $companyB) 403 'Company cannot list internal opportunities'

$leg = @{ origin = $hub; destination = $origin; pickupDate = $tomorrow; deliveryDate = $tomorrow; weightKg = 400; volumeM3 = 3 }
Check (Post '/api/quotes/spot-search' $leg (Session)) 401 'Search requires session'
Check (Invoke-WebRequest "$base/api/quotes/spot-search" -Method POST -ContentType 'application/json' -Headers @{Origin='https://invalid.example';'X-TF-Request'='portal'} -Body ($leg|ConvertTo-Json -Compress) -WebSession $companyB -SkipHttpErrorCheck -TimeoutSec 20) 403 'Foreign origin denied'
$r = Post '/api/quotes/spot-search' $leg $companyB
Check $r 200 'Customer searches matching Spot opportunity'
$match = (Data $r).items | Where-Object id -eq $spot
$allowed = 'availableFrom,availableUntil,destination,expiresOn,id,maxVolumeM3,maxWeightKg,origin'
if (!$match -or (($match.PSObject.Properties.Name | Sort-Object) -join ',') -ne $allowed) { throw 'Public match missing or returned internal fields.' }
if ($r.Content -match [regex]::Escape($sourceCode)) { throw 'Spot result disclosed the source code.' }
$overweight = $leg.Clone(); $overweight.weightKg = 501
if ((Data (Post '/api/quotes/spot-search' $overweight $companyB)).items.Count -ne 0) { throw 'Spot capacity filter failed.' }
$wrongDate = $leg.Clone(); $wrongDate.pickupDate = $today; $wrongDate.deliveryDate = $today
if ((Data (Post '/api/quotes/spot-search' $wrongDate $companyB)).items.Count -ne 0) { throw 'Spot date filter failed.' }
Write-Host 'PASS: Search filters route, load and dates and hides commercial and source details'

$first = $leg.Clone(); $first.clientRequestId = [guid]::NewGuid()
$first.description = 'TEST retorno con revisión comercial'; $first.amount = 1
$forged = $first.Clone(); $forged.destination = $alternate
Check (Post '/api/quotes/spot' @{ opportunityId = $spot; details = $forged } $companyB) 409 'Reject tampered destination'
$r = Post '/api/quotes/spot' @{ opportunityId = $spot; details = $first } $companyB
Check $r 201 'Request concession without automatic discount'; $quote1 = (Data $r).id
Check (Post '/api/quotes/spot' @{ opportunityId = $spot; details = $first } $companyB) 200 'Idempotent Spot request'
Check (Post '/api/quotes/requests' $first $companyB) 409 'Prevent reusing the request identifier across quote kinds'
$book = (Data (Get-Local '/api/quotes/requests' $companyB)).items | Where-Object id -eq $quote1
if ($null -ne $book.amount -or $book.spotOpportunityId -ne $spot) { throw 'Unapproved or forged price was persisted.' }
if ((Data (Get-Local '/api/quotes/requests' $companyA)).items | Where-Object id -eq $quote1) { throw 'Spot request leaked between companies.' }
$second = $leg.Clone(); $second.destination = $alternate; $second.clientRequestId = [guid]::NewGuid()
$r = Post '/api/quotes/spot' @{ opportunityId = $alternative; details = $second } $companyA
Check $r 201 'Request a competing destination for the same vehicle'; $quote2 = (Data $r).id
$offer = @{ version = 1; decision = 'approve'; vehicleTypeId = $type; amount = 135; currency = 'PEN'; conditions = 'TEST revisión manual'; offerValidUntil = $tomorrow; id = $quote1 }
Check (Post '/api/quotes/requests-review' $offer $companyB) 403 'Customer cannot set Spot price'
$wrongType = $offer.Clone(); $wrongType.vehicleTypeId = [guid]::NewGuid()
Check (Post '/api/quotes/requests-review' $wrongType $operations) 409 'Reject changing the Spot vehicle model'
Check (Post '/api/quotes/requests-review' $offer $operations) 204 'Approve exact price for the return'
$offer.id = $quote2
Check (Post '/api/quotes/requests-review' $offer $operations) 204 'Approve the competing offer'
Check (Post '/api/quotes/requests-accept' @{ id = $quote1; version = 2 } $companyA) 404 'Other company cannot accept the offer'
Check (Post '/api/quotes/requests-accept' @{ id = $quote1; version = 2 } $companyB) 204 'Accept agreed price'
Check (Post '/api/quotes/requests-accept' @{ id = $quote2; version = 2 } $companyA) 204 'Accept competing price'
Check (Post '/api/quotes/requests-convert' @{ id = $quote1; version = 3 } $operations) 409 'No reservation before the source delivery'

$driverEmail = "spot-driver-$tag@example.invalid"
$r = Post '/api/drivers/invite' @{ email = $driverEmail; name = 'TEST Spot driver' } $operations
Check $r 200 'Invite test driver'
Check (Post '/api/auth/activate-driver' @{ token = (Data $r).token; password = $password } (Session)) 204 'Activate test driver'
$r = Post '/api/auth/login' @{ email = $driverEmail; password = $password } $driver
Check $r 200 'Sign in the driver'
Check (Post '/api/drivers/assign' @{ id = $source.id; version = 3; driverId = (Data $r).id } $operations) 200 'Assign test driver'
foreach ($version in 4..6) {
    Check (Post '/api/drivers/advance' @{ id = $source.id; version = $version } $driver) 200 "Advance source at version $version"
}

$results = @(1, 2 | ForEach-Object -ThrottleLimit 2 -Parallel {
    $id = if ($_ -eq 1) { $using:quote1 } else { $using:quote2 }
    $session = if ($_ -eq 1) { $using:operations } else { $using:operations2 }
    $res = Invoke-WebRequest "$using:base/api/quotes/requests-convert" -Method POST -ContentType 'application/json' `
        -Headers $using:headers -Body (@{ id = $id; version = 3 } | ConvertTo-Json -Compress) `
        -WebSession $session -SkipHttpErrorCheck -TimeoutSec 20
    [pscustomobject]@{ id = $id; status = $res.StatusCode; content = $res.Content }
})
if ((($results.status | Sort-Object) -join ',') -ne '201,409') { throw "Concurrent conversion statuses: $($results.status -join ',')." }
$winner = $results | Where-Object status -eq 201
$r = Post '/api/quotes/requests-convert' @{ id = $winner.id; version = 3 } $operations
Check $r 200 'Retry successful conversion without another reservation'
if ((Data $r).code -ne ($winner.content | ConvertFrom-Json).code) { throw 'Conversion retry changed code.' }
$orders = (Data (Get-Local '/api/quotes/orders' $operations)).items
$created = @($orders | Where-Object origin -eq $hub)
if ($created.Count -ne 1 -or $created[0].amount -ne 135) { throw 'Double reservation or wrong approved amount.' }
$units = Invoke-WebRequest "http://localhost:5080/api/v1/fleet/availability?start=${tomorrow}T05:00:00Z&end=${end}T05:00:00Z&weightKg=400&volumeM3=3" -WebSession $operations -SkipHttpErrorCheck -TimeoutSec 20
if ($units.StatusCode -ne 200 -or ((Data $units).id -contains $sourceVehicleId)) { throw 'Spot did not reserve the source vehicle.' }
Check (Post '/api/quotes/spot-withdraw' @{ id = $spot } $companyB) 403 'Customer still cannot withdraw'
if ((Data (Post '/api/quotes/spot-search' $leg $companyB)).items.Count -ne 0 -or
    (Data (Post '/api/quotes/spot-search' $second $companyA)).items.Count -ne 0) { throw 'A consumed or sibling opportunity remains visible.' }
Write-Host 'PASS: Concurrent conversion reserved only the original vehicle once'
