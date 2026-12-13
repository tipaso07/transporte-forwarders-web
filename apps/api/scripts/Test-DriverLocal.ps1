# Integration regression checks for the driver PWA. Test-only accounts and orders on localhost.
param([switch]$PublicTracking, [switch]$OrderExceptions, [switch]$WebProxy)
$ErrorActionPreference='Stop'
$base='http://localhost:3001';$h=@{Origin=$base;'X-TF-Request'='portal'};$pw=$env:TF_DEV_FIXTURE_PASSWORD
if([string]::IsNullOrWhiteSpace($pw)){throw 'Set TF_DEV_FIXTURE_PASSWORD in the current session.'}
function Check($r,$code,$label){if($r.StatusCode-ne $code){throw "$label expected $code got $($r.StatusCode)"};"PASS: $label"}
function Session{[Microsoft.PowerShell.Commands.WebRequestSession]::new()}
function Post($route,$payload,$s){Invoke-WebRequest "$base$route" -Method POST -ContentType 'application/json' -Headers $h -Body ($payload|ConvertTo-Json -Depth 8 -Compress) -WebSession $s -SkipHttpErrorCheck}
function Read($route,$s){Invoke-WebRequest "$base$route" -WebSession $s -SkipHttpErrorCheck}
function Login($email,$s){$r=Post '/api/auth/login' @{email=$email;password=$pw} $s;if($r.StatusCode-ne 200){throw "Fixture login failed: $($r.StatusCode)"};($r.Content|ConvertFrom-Json)}
$api='http://localhost:5080'
$webHeaders=@{Origin='http://localhost:3000';'X-TF-Request'='portal'}
function Credential($action,$version,$session){
 Invoke-WebRequest "$api$credentialPath/$action" -Method POST -ContentType 'application/json' -Headers $h -Body (@{version=$version}|ConvertTo-Json -Compress) -WebSession $session -SkipHttpErrorCheck
}
function Track($code,$key,$originHeaders=$webHeaders){
 Invoke-WebRequest "$api/api/v1/tracking/lookup" -Method POST -ContentType 'application/json' -Headers $originHeaders -Body (@{code=$code;key=$key}|ConvertTo-Json -Compress) -SkipHttpErrorCheck
}
if($PublicTracking){
 $availability=Invoke-WebRequest "$api/api/v1/tracking/availability"
 if(-not ($availability.Content|ConvertFrom-Json).available){throw 'Start the local API with Tracking__Enabled=true.'}
}
$ops=Session;$a=Session;$b=Session;$driver=Session;$other=Session
$null=Login 'operations@example.invalid' $ops;$null=Login 'client-a@example.invalid' $a;$null=Login 'client-b@example.invalid' $b
$tag=[guid]::NewGuid().ToString('N').Substring(0,8).ToUpper()
function CreateDriver($email,$s){
 $r=Post '/api/drivers/invite' @{email=$email;name='TEST conductor'} $ops;if($r.StatusCode-ne 200){throw 'Invitation failed'}
 $token=($r.Content|ConvertFrom-Json).token
 $r=Post '/api/auth/activate-driver' @{token=$token;password=$pw} (Session);if($r.StatusCode-ne 204){throw 'Activation failed'}
 $r=Post '/api/auth/activate-driver' @{token=$token;password=$pw} (Session);if($r.StatusCode-ne 400){throw 'Token replay allowed'}
 $profile=Login $email $s;if($profile.roles -notcontains 'Driver' -or $profile.companies.Count-ne 0){throw 'Incorrect driver role'}
 $profile.id
}
$did=CreateDriver "driver-$tag@example.invalid" $driver;$otherId=CreateDriver "driver-other-$tag@example.invalid" $other
Check (Read '/api/quotes/orders' $driver) 403 'Driver cannot access commercial orders'
Check (Read '/api/drivers/accounts' $driver) 403 'Driver cannot list accounts'
Check (Post '/api/drivers/invite' @{email="denied-$tag@example.invalid";name='TEST'} $a) 403 'Client cannot invite drivers'
$today=[datetime]::UtcNow.AddHours(-5).ToString('yyyy-MM-dd')
$r=Post '/api/fleet/types' @{name="TEST-PWA-$tag";maxWeightKg=5000;maxVolumeM3=20} $ops;Check $r 201 'Type';$type=($r.Content|ConvertFrom-Json).id
foreach($suffix in @('1','2')){Check (Post '/api/fleet/vehicles' @{typeId=$type;plate="P$tag$suffix"} $ops) 201 'Unit'}
function Order($suffix){
 $origin="TEST-$tag-$suffix LIMA";$dest="TEST-$tag-$suffix CALLAO"
 $r=Post '/api/quotes/requests' @{clientRequestId=[guid]::NewGuid();origin=$origin;destination=$dest;pickupDate=$today;deliveryDate=$today;weightKg=100;volumeM3=1;description='TEST'} $a
 if($r.StatusCode-ne 201){throw 'Quote request failed'};$id=($r.Content|ConvertFrom-Json).id
 $r=Post '/api/quotes/requests-review' @{id=$id;version=1;decision='approve';vehicleTypeId=$type;amount=100;currency='PEN';conditions='TEST';offerValidUntil=$today} $ops;if($r.StatusCode-ne 204){throw 'Review failed'}
 $r=Post '/api/quotes/requests-accept' @{id=$id;version=2} $a;if($r.StatusCode-ne 204){throw 'Accept failed'}
 $r=Post '/api/quotes/requests-convert' @{id=$id;version=3} $ops;if($r.StatusCode-ne 201){throw 'Conversion failed'}
 ((Read '/api/quotes/orders' $ops).Content|ConvertFrom-Json).items|Where-Object origin -eq $origin
}
$metricsPath="$api/api/v1/dashboard/metrics"
Check (Invoke-WebRequest $metricsPath -SkipHttpErrorCheck) 401 'Dashboard requires session'
Check (Invoke-WebRequest $metricsPath -WebSession $driver -SkipHttpErrorCheck) 403 'Dashboard blocked for driver'
function GetMetrics($session){
 (Invoke-WebRequest $metricsPath -WebSession $session).Content | ConvertFrom-Json
}
$metricsA=GetMetrics $a
$metricsB=GetMetrics $b
if(!$metricsA.PSObject.Properties['activeOrders'] -or $metricsA.PSObject.Properties['availableVehicles']){throw 'Wrong dashboard customer fields.'}
$metricsOps=GetMetrics $ops
if(!$metricsOps.PSObject.Properties['availableVehicles'] -or $metricsOps.PSObject.Properties['activeUsers']){throw 'Wrong dashboard operations fields.'}
$admin=Session
$null=Login 'admin@example.invalid' $admin
$metricsAdmin=GetMetrics $admin
if(!$metricsAdmin.PSObject.Properties['activeUsers'] -or $metricsAdmin.PSObject.Properties['activeOrders']){throw 'Wrong dashboard admin fields.'}
$o1=Order '1';$o2=Order '2'
Check (Post '/api/drivers/prepare' @{id=$o1.id;version=1} $driver) 403 'Driver cannot prepare order'
foreach($o in @($o1,$o2)){
 Check (Post '/api/drivers/prepare' @{id=$o.id;version=1} $ops) 200 'Confirm service'
 Check (Post '/api/drivers/prepare' @{id=$o.id;version=2} $ops) 200 'Schedule pickup'
}
Check (Post '/api/drivers/assign' @{id=$o1.id;version=3;driverId=$did} $ops) 200 'Assign'
Check (Post '/api/drivers/assign' @{id=$o2.id;version=3;driverId=$did} $ops) 409 'Overlapping assignment denied'
$r=Read '/api/drivers/trips' $driver;Check $r 200 'Driver trips'
if(($r.Content|ConvertFrom-Json).items[0].id-ne $o1.id -or $r.Content-match '"amount"|"currency"|"plate"'){throw 'Trip disclosure'}
Check (Post '/api/drivers/advance' @{id=$o1.id;version=4} $other) 404 'Other driver denied'
Check (Post '/api/drivers/advance' @{id=$o1.id;version=4} $a) 403 'Customer denied'
Check (Post '/api/drivers/incident' @{id=$o1.id;version=4;reason='TEST demora'} $driver) 200 'Incident'
Check (Post '/api/drivers/advance' @{id=$o1.id;version=4} $driver) 409 'Stale version denied'
if($PublicTracking){
 $code='TF-{0:000000}' -f $o1.number
 $credentialPath="/api/v1/orders/$code/tracking-credential"
 Check (Credential 'rotate' 0 $a) 403 'Tracking credential blocked for client'
 Check (Credential 'rotate' 0 $driver) 403 'Tracking credential blocked for driver'
 $r=Credential 'rotate' 0 $ops
 Check $r 200 'Operations issues public tracking key'
 $credential=$r.Content|ConvertFrom-Json
 $trackingKey=$credential.key
 if($trackingKey.Length -ne 43 -or $credential.version -ne 1){throw 'Invalid key format or initial version.'}
 Check (Credential 'rotate' 0 $ops) 409 'Stale tracking rotation rejected'
 $r=Invoke-WebRequest "$api$credentialPath" -WebSession $ops
 $metadata=$r.Content|ConvertFrom-Json
 if(!$metadata.active -or $metadata.PSObject.Properties['key']){throw 'Tracking credential metadata exposed the secret.'}
 Check (Track $code $trackingKey $h) 403 'Lookup requires the website origin'
 $r=Track $code $trackingKey
 Check $r 200 'Anonymous lookup before pickup'

 if ($WebProxy) {
    $credentialUrl="$base/api/tracking-credential?code=$code"
    Check (Invoke-WebRequest $credentialUrl -WebSession $a -SkipHttpErrorCheck) 403 'Portal BFF protects tracking credential'
    Check (Invoke-WebRequest $credentialUrl -WebSession $ops -SkipHttpErrorCheck) 200 'Operations reads credential metadata through portal'
    $publicUrl='http://localhost:3000/api/tracking'
    $publicHeaders=@{Origin='http://localhost:3000';'X-TF-Request'='tracking'}
    $lookup=@{code=$code;key=$trackingKey}|ConvertTo-Json -Compress
    $result=Invoke-WebRequest $publicUrl -Method POST -ContentType 'application/json' -Headers $publicHeaders -Body $lookup -SkipHttpErrorCheck
    Check $result 200 'Public website forwards authorized lookup'
    $publicFields=(($result.Content|ConvertFrom-Json).PSObject.Properties.Name | Sort-Object) -join ','
    if ($publicFields -ne 'code,milestones,scheduledDelivery,scheduledPickup,state' -or $result.Headers.'Cache-Control' -notcontains 'no-store') {throw 'Public website response reveals unexpected fields or can be cached'}
    $publicHeaders.Origin='https://untrusted.example.invalid'
    Check (Invoke-WebRequest $publicUrl -Method POST -ContentType 'application/json' -Headers $publicHeaders -Body $lookup -SkipHttpErrorCheck) 403 'Public website blocks foreign origin'
 }
 $publicResult=$r.Content|ConvertFrom-Json
 if($publicResult.state -ne 'pending_pickup' -or $publicResult.milestones.Count -ne 0){throw 'Wrong initial public milestones.'}
 $badKey=-join ('A'*43)
 $wrong=Track $code $badKey
 $missing=Track 'TF-9223372036854775807' $trackingKey
 Check $wrong 404 'Wrong public key denied'
 Check $missing 404 'Nonexistent public order denied'
 if($wrong.Content -cne $missing.Content){throw 'Lookup discloses order existence.'}
}
$version=5
if ($OrderExceptions) {
    $timeline=(Read "/api/drivers/timeline?id=$($o1.id)" $ops).Content | ConvertFrom-Json
    $incident=$timeline | Where-Object state -eq 'incident'
    if (!$incident.incidentId -or $incident.note -ne 'TEST demora') { throw 'Operations cannot review the reported incident' }
    $resolution=@{ id=$o1.id; version=5; incidentId=$incident.incidentId; reason='TEST resolved' }
    Check (Post '/api/drivers/resolve-incident' $resolution $a) 403 'Customer cannot resolve incident'
    Check (Post '/api/drivers/resolve-incident' $resolution $ops) 200 'Operations resolves incident'
    $resolution.version=6
    Check (Post '/api/drivers/resolve-incident' $resolution $ops) 409 'Cannot resolve incident twice'
    $publicHistory=(Read "/api/drivers/timeline?id=$($o1.id)" $a).Content | ConvertFrom-Json
    if ($publicHistory | Where-Object { $_.incidentId -or $_.note }) { throw 'Incident details leaked to customer' }
    Check (Post '/api/drivers/advance' @{id=$o1.id;version=6} $driver) 200 'Driver marks picked up'
    Check (Post '/api/drivers/cancel' @{id=$o1.id;version=7;reason='TEST'} $ops) 409 'Cannot cancel after pickup'
    Check (Post '/api/drivers/correct' @{id=$o1.id;version=7;reason='TEST correction'} $ops) 200 'Operations corrects mistaken pickup'
    if ($PublicTracking) {
        $corrected=Track $code $trackingKey
        Check $corrected 200 'Public status after correction'
        $current=$corrected.Content | ConvertFrom-Json
        if ($current.state -ne 'pending_pickup' -or $current.milestones.Count -ne 0) { throw 'Corrected milestone is public' }
    }
    $version=8
}
foreach($expected in @('cargo_picked_up','in_transit','delivered')){
 $r=Post '/api/drivers/advance' @{id=$o1.id;version=$version} $driver;Check $r 200 "Advance $expected"
 $v=$r.Content|ConvertFrom-Json;if($v.state-ne $expected){throw 'Wrong state'};$version=$v.version
}
if($PublicTracking){
 $r=Track $code $trackingKey
 Check $r 200 'Public lookup after delivery'
 $publicResult=$r.Content|ConvertFrom-Json
 if($publicResult.state -ne 'delivered' -or ($publicResult.milestones.state -join ',') -ne 'cargo_picked_up,in_transit,delivered'){throw 'Wrong public milestone sequence.'}
 if((($publicResult.PSObject.Properties.Name | Sort-Object) -join ',') -ne 'code,milestones,scheduledDelivery,scheduledPickup,state,supportPath'){throw 'Unexpected public response fields.'}
 foreach($event in $publicResult.milestones){
  if((($event.PSObject.Properties.Name | Sort-Object) -join ',') -ne 'date,state'){throw 'Unexpected public milestone fields.'}
 }
 $r=Credential 'rotate' 1 $ops
 Check $r 200 'Rotate shares new key'
 $replacementKey=($r.Content|ConvertFrom-Json).key
 Check (Track $code $trackingKey) 404 'Old public key denied'
 Check (Track $code $replacementKey) 200 'Replacement public key works'
 Check (Credential 'revoke' 2 $ops) 204 'Revoke public tracking'
 Check (Track $code $replacementKey) 404 'Revoked key denied'
}
Check (Post '/api/drivers/advance' @{id=$o1.id;version=$version} $driver) 409 'Completed trip cannot advance'
$r=Read "/api/drivers/timeline?id=$($o1.id)" $a;Check $r 200 'Customer timeline'
if(($r.Content|ConvertFrom-Json)[-1].state-ne 'delivered' -or $r.Content-match 'TEST demora'){throw 'Timeline disclosure'}
Check (Read "/api/drivers/timeline?id=$($o1.id)" $b) 404 'Other company denied'
$currentA=GetMetrics $a
$currentB=GetMetrics $b
if($currentA.deliveredOrders -ne ($metricsA.deliveredOrders+1) -or $currentA.activeOrders -ne ($metricsA.activeOrders+1)){throw 'Delivery not counted on the right company dashboard.'}
foreach($field in @('activeOrders','inTransit','deliveredOrders','pendingQuotes')){
 if($currentB.$field -ne $metricsB.$field){throw 'Other company dashboard changed.'}
}
'PASS: Dashboard metrics reflect delivery and isolate companies'
Check (Post '/api/drivers/assign' @{id=$o2.id;version=3;driverId=$did} $ops) 200 'Next trip assigned'
$r=Read '/api/drivers/trips' $driver;Check $r 200 'Next trip default'
if(($r.Content|ConvertFrom-Json).items[0].id-ne $o2.id){throw 'Wrong default trip'}
Check (Post '/api/drivers/account-status' @{id=$did;isActive=$false} $ops) 204 'Revoke access'
Check (Read '/api/drivers/trips' $driver) 401 'Revoked session denied'
Check (Post '/api/drivers/assign' @{id=$o2.id;version=4;driverId=$otherId;reason='TEST replacement'} $ops) 200 'Reassignment after revocation'

if ($OrderExceptions) {
    $tomorrow=[datetime]::UtcNow.AddHours(-5).AddDays(1).ToString('yyyy-MM-dd')
    $reschedule=@{id=$o2.id;version=5;pickupDate=$tomorrow;deliveryDate=$tomorrow;reason='TEST reschedule'}
    Check (Post '/api/drivers/reschedule' $reschedule $other) 403 'Driver cannot reschedule'
    Check (Post '/api/drivers/reschedule' $reschedule $ops) 200 'Operations reschedules before pickup'
    Check (Post '/api/drivers/reschedule' $reschedule $ops) 409 'Stale reschedule rejected'
    $orders=((Read '/api/quotes/orders' $ops).Content|ConvertFrom-Json).items
    $changed=$orders|Where-Object id -eq $o2.id
    if ($changed.pickupDate -ne $tomorrow -or $changed.deliveryDate -ne $tomorrow -or $changed.driverId -or $changed.state -ne 'pickup_scheduled') { throw 'Reschedule did not update order and clear assignment' }
    Check (Post '/api/drivers/cancel' @{id=$o2.id;version=6;reason='TEST cancel'} $ops) 200 'Operations cancels before pickup'
    $remaining=((Read '/api/drivers/trips' $other).Content|ConvertFrom-Json).items
    if ($remaining | Where-Object id -eq $o2.id) { throw 'Cancelled trip remains assigned' }
}
foreach($path in @('/conductor/manifest.webmanifest','/conductor/sw.js','/conductor/icon-192.png','/conductor/icon-512.png')){Check (Read $path (Session)) 200 "PWA asset $path"}
