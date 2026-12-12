# Integration regression checks for the driver PWA. Test-only accounts and orders on localhost.
$ErrorActionPreference='Stop'
$base='http://localhost:3001';$h=@{Origin=$base;'X-TF-Request'='portal'};$pw=$env:TF_DEV_FIXTURE_PASSWORD
if([string]::IsNullOrWhiteSpace($pw)){throw 'Set TF_DEV_FIXTURE_PASSWORD in the current session.'}
function Check($r,$code,$label){if($r.StatusCode-ne $code){throw "$label expected $code got $($r.StatusCode)"};"PASS: $label"}
function Session{[Microsoft.PowerShell.Commands.WebRequestSession]::new()}
function Post($route,$payload,$s){Invoke-WebRequest "$base$route" -Method POST -ContentType 'application/json' -Headers $h -Body ($payload|ConvertTo-Json -Depth 8 -Compress) -WebSession $s -SkipHttpErrorCheck}
function Read($route,$s){Invoke-WebRequest "$base$route" -WebSession $s -SkipHttpErrorCheck}
function Login($email,$s){$r=Post '/api/auth/login' @{email=$email;password=$pw} $s;if($r.StatusCode-ne 200){throw "Fixture login failed: $($r.StatusCode)"};($r.Content|ConvertFrom-Json)}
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
$version=5
foreach($expected in @('cargo_picked_up','in_transit','at_destination','delivered')){
 $r=Post '/api/drivers/advance' @{id=$o1.id;version=$version} $driver;Check $r 200 "Advance $expected"
 $v=$r.Content|ConvertFrom-Json;if($v.state-ne $expected){throw 'Wrong state'};$version=$v.version
}
Check (Post '/api/drivers/advance' @{id=$o1.id;version=$version} $driver) 409 'Completed trip cannot advance'
$r=Read "/api/drivers/timeline?id=$($o1.id)" $a;Check $r 200 'Customer timeline'
if(($r.Content|ConvertFrom-Json)[-1].state-ne 'delivered' -or $r.Content-match 'TEST demora'){throw 'Timeline disclosure'}
Check (Read "/api/drivers/timeline?id=$($o1.id)" $b) 404 'Other company denied'
Check (Post '/api/drivers/assign' @{id=$o2.id;version=3;driverId=$did} $ops) 200 'Next trip assigned'
$r=Read '/api/drivers/trips' $driver;Check $r 200 'Next trip default'
if(($r.Content|ConvertFrom-Json).items[0].id-ne $o2.id){throw 'Wrong default trip'}
Check (Post '/api/drivers/account-status' @{id=$did;isActive=$false} $ops) 204 'Revoke access'
Check (Read '/api/drivers/trips' $driver) 401 'Revoked session denied'
Check (Post '/api/drivers/assign' @{id=$o2.id;version=4;driverId=$otherId;reason='TEST replacement'} $ops) 200 'Reassignment after revocation'
foreach($path in @('/conductor/manifest.webmanifest','/conductor/sw.js','/conductor/icon-192.png','/conductor/icon-512.png')){Check (Read $path (Session)) 200 "PWA asset $path"}
