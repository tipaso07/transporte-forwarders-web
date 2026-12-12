# Integration smoke tests against the isolated, running development API and portal.
# Requires fixtures provisioned with --provision-dev-fixtures and TF_DEV_FIXTURE_PASSWORD.
# Creates synthetic TEST records only in the loopback development database.
param([string]$Api = 'http://127.0.0.1:5080', [string]$Portal = 'http://localhost:3001')
$ErrorActionPreference='Stop'
if ($Api -ne 'http://127.0.0.1:5080' -or $Portal -ne 'http://localhost:3001') { throw 'Run these fixtures only on the designated local development servers.' }
$pw=$env:TF_DEV_FIXTURE_PASSWORD
if ([string]::IsNullOrWhiteSpace($pw)) { throw 'Set TF_DEV_FIXTURE_PASSWORD in the current session.' }
$headers=@{Origin=$Portal;'X-TF-Request'='portal'}
function Assert($label,$actual,$expected) {
    if ($actual -ne $expected) { throw "$label failed: expected $expected, got $actual" }
    Write-Output "PASS: $label"
}
function Session { [Microsoft.PowerShell.Commands.WebRequestSession]::new() }
function Post($url,$inputData,$session) {
    Invoke-WebRequest $url -Method Post -Headers $headers -ContentType 'application/json' -Body ($inputData|ConvertTo-Json -Compress) -WebSession $session -SkipHttpErrorCheck
}
function Login($base,$email,$session) { Post $base @{email=$email;password=$pw} $session }

$a=Session; $b=Session; $admin=Session; $ops=Session
$r=Invoke-WebRequest "$Api/api/v1/auth/me" -SkipHttpErrorCheck; Assert 'Anonymous session rejected' $r.StatusCode 401
$r=Invoke-WebRequest "$Api/api/v1/auth/login" -Method Post -ContentType 'application/json' -Body '{}' -SkipHttpErrorCheck;Assert 'Missing CSRF header rejected' $r.StatusCode 403
$r=Login "$Api/api/v1/auth/login" 'client-a@example.invalid' $a;Assert 'Client A authenticates' $r.StatusCode 200;$aid=($r.Content|ConvertFrom-Json).companies[0].id
if ($r.Headers.'Set-Cookie' -notmatch 'httponly') { throw 'Session cookie must be HttpOnly' }
$r=Login "$Api/api/v1/auth/login" 'client-b@example.invalid' $b;Assert 'Client B authenticates' $r.StatusCode 200;$bid=($r.Content|ConvertFrom-Json).companies[0].id
$r=Invoke-WebRequest "$Api/api/v1/companies/" -WebSession $a -SkipHttpErrorCheck;Assert 'Client A list scope' ($r.Content|ConvertFrom-Json).items[0].id $aid
$r=Invoke-WebRequest "$Api/api/v1/companies/$bid" -WebSession $a -SkipHttpErrorCheck;Assert 'Cross-company access denied' $r.StatusCode 404
$r=Post "$Api/api/v1/companies/" @{legalName='TEST unauthorized';countryCode='PE';taxId='TEST-BAD'} $a;Assert 'Client cannot create company' $r.StatusCode 403
$r=Login "$Api/api/v1/auth/login" 'admin@example.invalid' $admin;Assert 'Administrator authenticates' $r.StatusCode 200
$email="invite-$([guid]::NewGuid().ToString('N').Substring(0,12))@example.invalid"
$invite=@{email=$email;role='Customer'}
$r=Post "$Api/api/v1/companies/$aid/invitations" $invite $a;Assert 'Customer cannot invite accounts' $r.StatusCode 404
$r=Post "$Api/api/v1/companies/$aid/invitations" $invite $admin;Assert 'Second active account denied' $r.StatusCode 409
$companyTag=[guid]::NewGuid().ToString('N').Substring(0,10)
$r=Post "$Api/api/v1/companies/" @{legalName="TEST Empresa $companyTag";countryCode='PE';taxId="TEST-$companyTag"} $admin;Assert 'Create isolated test company' $r.StatusCode 201
$testCompany=($r.Content|ConvertFrom-Json).id
$r=Post "$Api/api/v1/companies/$testCompany/invitations" @{email=$email;role='Administrator'} $admin;Assert 'Internal role escalation denied' $r.StatusCode 400
$r=Post "$Api/api/v1/companies/$testCompany/invitations" $invite $admin;Assert 'Invitation created' $r.StatusCode 200;$firstToken=($r.Content|ConvertFrom-Json).token
$email2="invite-$([guid]::NewGuid().ToString('N').Substring(0,12))@example.invalid"
$r=Post "$Api/api/v1/companies/$testCompany/invitations" @{email=$email2;role='Customer'} $admin;Assert 'Invitation replaced' $r.StatusCode 200;$token=($r.Content|ConvertFrom-Json).token
$r=Post "$Api/api/v1/auth/accept-invitation" @{token=$firstToken;name='Cliente TEST';password=$pw} (Session);Assert 'Superseded invitation denied' $r.StatusCode 400
$accept=@{token=$token;name='Cliente TEST';password=$pw}
$r=Post "$Api/api/v1/auth/accept-invitation" $accept (Session);Assert 'Invitation accepted' $r.StatusCode 204
$r=Post "$Api/api/v1/auth/accept-invitation" $accept (Session);Assert 'Invitation replay denied' $r.StatusCode 400
$r=Post "$Api/api/v1/companies/$testCompany/invitations" $invite $admin;Assert 'One active account enforced' $r.StatusCode 409
$testSession=Session
$r=Login "$Api/api/v1/auth/login" $email2 $testSession;Assert 'New business account signs in' $r.StatusCode 200
$member=($r.Content|ConvertFrom-Json).id
$r=Post "$Api/api/v1/companies/$testCompany/membership-status" @{userId=$member;isActive=$false} $admin;Assert 'Deactivate access' $r.StatusCode 204
$r=Invoke-WebRequest "$Api/api/v1/auth/me" -WebSession $testSession -SkipHttpErrorCheck;Assert 'Previous session revoked' $r.StatusCode 401
$r=Post "$Api/api/v1/companies/$testCompany/membership-status" @{userId=$member;isActive=$true} $admin;Assert 'Reactivate access' $r.StatusCode 204
$r=Login "$Api/api/v1/auth/login" 'operations@example.invalid' $ops;Assert 'Operations authenticates' $r.StatusCode 200
$r=Invoke-WebRequest "$Api/api/v1/fleet/vehicles" -WebSession $a -SkipHttpErrorCheck;Assert 'Customer cannot view internal fleet' $r.StatusCode 403
$tag=[guid]::NewGuid().ToString('N').Substring(0,8)
$type=@{name="TEST-$tag";maxWeightKg=4500;maxVolumeM3=29}
$r=Post "$Api/api/v1/fleet/types" $type $admin;Assert 'Administrator without Operations denied' $r.StatusCode 403
$r=Post "$Api/api/v1/fleet/types" $type $ops;Assert 'Type registered' $r.StatusCode 201;$typeId=($r.Content|ConvertFrom-Json).id
$vehicle=@{typeId=$typeId;plate="TEST$tag"}
$r=Post "$Api/api/v1/fleet/vehicles" $vehicle $ops;Assert 'Vehicle registered' $r.StatusCode 201;$vehicleId=($r.Content|ConvertFrom-Json).id
$r=Post "$Api/api/v1/fleet/vehicles" $vehicle $ops;Assert 'Duplicate plate denied' $r.StatusCode 409
$start=[datetimeoffset]::UtcNow.AddDays(3);$end=$start.AddHours(8)
$query="start=$([uri]::EscapeDataString($start.ToString('o')))&end=$([uri]::EscapeDataString($end.ToString('o')))&weightKg=4000&volumeM3=25"
$r=Invoke-WebRequest "$Api/api/v1/fleet/availability?$query" -WebSession $ops -SkipHttpErrorCheck;Assert 'Vehicle available before block' (($r.Content|ConvertFrom-Json).id -contains $vehicleId) $true
$block=@{startsAt=$start.ToString('o');endsAt=$end.ToString('o');kind='maintenance'}
$r=Post "$Api/api/v1/fleet/vehicles/$vehicleId/blocks" $block $ops;Assert 'Calendar block created' $r.StatusCode 201
$r=Post "$Api/api/v1/fleet/vehicles/$vehicleId/blocks" $block $ops;Assert 'Calendar conflict denied' $r.StatusCode 409
$r=Invoke-WebRequest "$Api/api/v1/fleet/availability?$query" -WebSession $ops -SkipHttpErrorCheck;Assert 'Blocked unit excluded' (($r.Content|ConvertFrom-Json).id -contains $vehicleId) $false
$clone=Session;foreach($cookie in $a.Cookies.GetCookies([uri]$Api)){$clone.Cookies.Add($cookie)}
$r=Invoke-WebRequest "$Api/api/v1/auth/logout" -Method Post -Headers $headers -WebSession $a -SkipHttpErrorCheck;Assert 'Logout succeeds' $r.StatusCode 204
$r=Invoke-WebRequest "$Api/api/v1/auth/me" -WebSession $clone -SkipHttpErrorCheck;Assert 'Old session invalid' $r.StatusCode 401
$browser=Session
$r=Login "$Portal/api/auth/login" 'client-b@example.invalid' $browser;Assert 'Same-origin BFF login' $r.StatusCode 200
$r=Invoke-WebRequest "$Portal/dashboard" -WebSession $browser -SkipHttpErrorCheck;Assert 'Dashboard renders' $r.StatusCode 200
$r=Invoke-WebRequest "$Portal/api/fleet/vehicles" -WebSession $browser -SkipHttpErrorCheck;Assert 'BFF rejects customer on fleet' $r.StatusCode 403
$r=Invoke-WebRequest "$Portal/api/auth/logout" -Method Post -Headers $headers -WebSession $browser -SkipHttpErrorCheck;Assert 'BFF logout succeeds' $r.StatusCode 204
$r=Invoke-WebRequest "$Portal/api/auth/me" -WebSession $browser -SkipHttpErrorCheck;Assert 'BFF session invalid' $r.StatusCode 401