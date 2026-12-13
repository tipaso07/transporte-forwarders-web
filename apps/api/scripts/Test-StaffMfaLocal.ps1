# PowerShell 7. Tests only the dedicated local database and fictional users.
param([switch]$ReplaceExisting)
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:3001'
$headers = @{Origin=$base; 'X-TF-Request'='portal'}
$pw=$env:TF_DEV_FIXTURE_PASSWORD
if (!$pw) { throw 'Set TF_DEV_FIXTURE_PASSWORD from the local fixture.' }
$db=[System.Data.Common.DbConnectionStringBuilder]::new()
$db.psbase.ConnectionString=$env:ConnectionStrings__Portal
if ($db['Database'] -ne 'transfwd_mfa_dev' -or $db['Host'] -notin @('localhost','127.0.0.1')) {
    throw 'Use only the dedicated local MFA database.'
}

function Session { [Microsoft.PowerShell.Commands.WebRequestSession]::new() }
function Post($action,$payload,$session,$customHeaders=$headers) {
    Invoke-WebRequest "$base/api/auth/$action" -Method POST -Headers $customHeaders -ContentType 'application/json' -Body ($payload|ConvertTo-Json -Compress) -WebSession $session -SkipHttpErrorCheck
}
function GetRoute($path,$session) { Invoke-WebRequest "$base$path" -WebSession $session -SkipHttpErrorCheck }
function Check($r,$code,$label) {
    if ($r.StatusCode -ne $code) { throw "$label expected $code, got $($r.StatusCode)" }
    "PASS: $label"
}
function Login($email,$session) { Post login @{email=$email;password=$pw} $session }
function Issue($email) {
    $env:StaffMfa__Email=$email
    $operation=if ($ReplaceExisting) { '--replace-staff-mfa' } else { '--issue-staff-mfa' }
    $output=dotnet run --project apps/api/TransporteForwarders.Api.csproj --no-build --no-launch-profile -- $operation
    if ($LASTEXITCODE -ne 0) { throw 'Could not issue a fixture enrollment code.' }
    $code=@($output | Where-Object {$_ -match '^[A-Za-z0-9_-]{24}$'})
    if ($code.Count -ne 1) { throw 'Enrollment code format is invalid.' }
    return $code[0]
}
function Totp($seed, [long]$step=[Math]::Floor([DateTimeOffset]::UtcNow.ToUnixTimeSeconds()/30)) {
    $buffer=0; $bits=0; $bytes=[Collections.Generic.List[byte]]::new()
    foreach ($c in $seed.ToCharArray()) {
        $value='ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.IndexOf($c)
        if ($value -lt 0) { throw 'Invalid fixture base32 secret.' }
        $buffer=($buffer -shl 5) -bor $value
        $bits+=5
        if ($bits -ge 8) {
            $bits-=8
            $bytes.Add([byte](($buffer -shr $bits) -band 255))
            $buffer=$buffer -band ((1 -shl $bits)-1)
        }
    }
    $counter=[BitConverter]::GetBytes($step)
    if ([BitConverter]::IsLittleEndian) { [Array]::Reverse($counter) }
    $digest=[Security.Cryptography.HMACSHA1]::HashData($bytes.ToArray(),$counter)
    $offset=$digest[-1] -band 15
    $value=([int]($digest[$offset] -band 127) -shl 24) -bor ([int]$digest[$offset+1] -shl 16) -bor ([int]$digest[$offset+2] -shl 8) -bor [int]$digest[$offset+3]
    ($value % 1000000).ToString('D6')
}

Check (Post mfa-verify @{code='000000';recovery=$false} (Session)) 401 'MFA without password is denied'
$client=Session
Check (Login 'client-a@example.invalid' $client) 200 'Customer still signs in with password'
Check (Post mfa-enroll @{code='a'*24} $client) 401 'Customer cannot enroll as staff'

foreach ($account in @(
    @{Email='admin@example.invalid';Role='Administrator';Allowed='/api/drivers/accounts';Denied='/api/fleet/types'},
    @{Email='operations@example.invalid';Role='Operations';Allowed='/api/fleet/types'}
)) {
    $enrollment=Issue $account.Email
    $staff=Session
    $r=Login $account.Email $staff
    Check $r 202 "$($account.Role) password starts enrollment"
    if (($r.Content|ConvertFrom-Json).next -ne 'enroll' -or $r.Headers.'Set-Cookie' -notmatch '(?i)httponly') {
        throw 'Missing enrollment step or HttpOnly challenge.'
    }
    Check (GetRoute '/api/auth/me' $staff) 401 'Pending cookie is not an authenticated session'
    Check (GetRoute $account.Allowed $staff) 401 'Pending cookie cannot access the protected endpoint'
    Check (Post mfa-enroll @{code=$enrollment} $staff @{Origin='https://foreign.example.invalid'; 'X-TF-Request'='portal'}) 403 'Cross-site enrollment denied'
    $r=Post mfa-enroll @{code=$enrollment} $staff
    Check $r 200 'Enrollment code yields a QR'
    $setup=$r.Content|ConvertFrom-Json
    if ($setup.setupKey -notmatch '^[A-Z2-7]{32}$' -or $setup.qrImage -notmatch '^data:image/svg\+xml;base64,' -or $r.Headers.'Cache-Control' -notcontains 'no-store') {
        throw 'Invalid enrollment data or cache settings.'
    }
    Check (Post mfa-enroll @{code=$enrollment} $staff) 401 'Enrollment code cannot be reused'
    $code=Totp $setup.setupKey
    $wrong=if($code -ne '000000'){'000000'}else{'000001'}
    Check (Post mfa-verify @{code=$wrong;recovery=$false} $staff) 401 'Incorrect authenticator code denied'
    $r=Post mfa-verify @{code=$code;recovery=$false} $staff
    Check $r 200 'Authenticator completes enrollment'
    $result=$r.Content|ConvertFrom-Json
    if ($result.session.roles -notcontains $account.Role -or $result.recoveryCodes.Count -ne 10 -or $result.recoveryRemaining -ne 10) {
        throw 'Wrong role or backup code count.'
    }
    Check (GetRoute '/api/auth/me' $staff) 200 'MFA survives security stamp validation'
    Check (GetRoute $account.Allowed $staff) 200 'Expected role permission works after MFA'
    if ($account.Denied) { Check (GetRoute $account.Denied $staff) 403 'MFA does not grant another role' }
    Check (Post mfa-verify @{code=$code;recovery=$false} $staff) 401 'Successful challenge cannot be reused'

    $retry=Session
    $r=Login $account.Email $retry
    Check $r 202 'New staff login requires authenticator'
    if (($r.Content|ConvertFrom-Json).next -ne 'verify') { throw 'Enrolled account did not request verification.' }
    Check (Post mfa-verify @{code=$code;recovery=$false} $retry) 401 'Already used TOTP step cannot open another session'
    $r=Post mfa-verify @{code=$result.recoveryCodes[0];recovery=$true} $retry
    Check $r 200 'Backup code opens a session without the phone'
    if (($r.Content|ConvertFrom-Json).recoveryRemaining -ne 9) { throw 'Backup code was not consumed.' }
    Check (GetRoute $account.Allowed $retry) 200 'Recovery preserves assigned role'

    $unused=Session
    Check (Login $account.Email $unused) 202 'Subsequent login still requires MFA'
    Check (Post mfa-verify @{code=$result.recoveryCodes[0];recovery=$true} $unused) 401 'Backup code cannot be reused'
    $previousPending=$unused.Cookies.GetCookies([uri]$base)['tf.mfa.dev'].Value
    Check (Post mfa-cancel @{} $unused) 204 'Cancel clears verification'
    $replay=Session
    $replay.Cookies.Add([uri]$base,[Net.Cookie]::new('tf.mfa.dev',$previousPending,'/'))
    Check (Post mfa-verify @{code=$result.recoveryCodes[1];recovery=$true} $replay) 401 'Cancelled challenge cannot be replayed'

    if ($account.Role -eq 'Operations') {
        $parallel=Session
        Check (Login $account.Email $parallel) 202 'Staff login starts a new challenge after cancelling'
        $pending=$parallel.Cookies.GetCookies([uri]$base)['tf.mfa.dev'].Value
        $second=Session
        $second.Cookies.Add([uri]$base,[Net.Cookie]::new('tf.mfa.dev',$pending,'/'))
        $endpoint="$base/api/auth/mfa-verify"
        $payload=@{code=$result.recoveryCodes[1];recovery=$true}|ConvertTo-Json -Compress
        $outcomes=@($parallel,$second)|ForEach-Object -Parallel {
            (Invoke-WebRequest $using:endpoint -Method POST -Headers $using:headers -ContentType 'application/json' -Body $using:payload -WebSession $_ -SkipHttpErrorCheck).StatusCode
        } -ThrottleLimit 2
        if (($outcomes|Sort-Object) -join ',' -ne '200,401') { throw "Unexpected concurrent outcomes: $outcomes" }
        'PASS: Concurrent uses of one backup code succeed only once'
    }
}
