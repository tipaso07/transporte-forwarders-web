# PowerShell 7. Sends requests only to the local portal backed by transfwd_recovery_dev.
param([switch]$ReplaceExistingMfa)
$ErrorActionPreference='Stop'
$db=[System.Data.Common.DbConnectionStringBuilder]::new()
$db.psbase.ConnectionString=$env:ConnectionStrings__Portal
if ($db['Database'] -ne 'transfwd_recovery_dev' -or $db['Host'] -notin @('127.0.0.1','localhost') -or
    $env:ASPNETCORE_ENVIRONMENT -ne 'Development' -or $env:PasswordRecovery__DevelopmentMailbox -ne 'true') {
    throw 'This test requires the dedicated local recovery database and mailbox.'
}
if (!$env:TF_DEV_FIXTURE_PASSWORD) { throw 'Set TF_DEV_FIXTURE_PASSWORD from the local fixture.' }
$base=$env:Portal__Origin
$uri=[uri]$base
if ($uri.Scheme -ne 'http' -or ($uri.Host -ne 'localhost' -and $uri.Host -notmatch '^(127\.0\.0\.1|192\.168\.\d{1,3}\.\d{1,3})$')) {
    throw 'Use a designated local portal origin.'
}
$h=@{Origin=$base;'X-TF-Request'='portal'}
$oldPassword=$env:TF_DEV_FIXTURE_PASSWORD
$newPassword='Test!9'+[guid]::NewGuid().ToString('N')
function Session { [Microsoft.PowerShell.Commands.WebRequestSession]::new() }
function Post($resource,$data,$session,$headers=$h) {
    Invoke-WebRequest "$base/api/auth/$resource" -Method POST -Headers $headers -ContentType 'application/json' -Body ($data|ConvertTo-Json -Compress) -WebSession $session -NoProxy -SkipHttpErrorCheck
}
function SessionInfo($session) { Invoke-WebRequest "$base/api/auth/me" -WebSession $session -NoProxy -SkipHttpErrorCheck }
function Check($response,$code,$label) {
    if ($response.StatusCode -ne $code) { throw "$label expected $code, got $($response.StatusCode)" }
    "PASS: $label"
}
function LocalCommand($argument,$pattern) {
    $lines=dotnet run --project apps/api/TransporteForwarders.Api.csproj --no-build --no-launch-profile -- $argument
    if ($LASTEXITCODE -ne 0) { throw "Local command $argument failed." }
    $matched=@($lines|Where-Object {$_ -match $pattern})
    if ($matched.Count -ne 1) { throw "Local command $argument did not return its expected result." }
    return $matched[0]
}
function ReadLink($email) {
    $env:PasswordRecovery__Email=$email
    LocalCommand '--read-dev-password-recovery' '#token=[A-Za-z0-9_-]{43}$'
}
function Login($email,$password,$session) { Post login @{email=$email;password=$password} $session }

$customer='client-a@example.invalid'
$oldSession=Session
Check (Login $customer $oldPassword $oldSession) 200 'Original customer session issued'
$existing=Post 'forgot-password' @{email=$customer} (Session)
Check $existing 202 'Recovery request for known address accepted'
$missing=Post 'forgot-password' @{email='not-registered@example.invalid'} (Session)
Check $missing 202 'Recovery request for unknown address has same status'
if ($existing.Content -ne $missing.Content -or $existing.Content -match 'token|https?://' -or
    $existing.Headers.'Cache-Control' -notcontains 'no-store') { throw 'The recovery response leaks details or is cacheable.' }
'PASS: Known and unknown addresses get identical, non-cacheable responses'
$foreign=@{Origin='https://foreign.example.invalid';'X-TF-Request'='portal'}
Check (Post 'forgot-password' @{email=$customer} (Session) $foreign) 403 'Foreign origin cannot request recovery'
$link=ReadLink $customer
if (!$link.StartsWith("$base/restablecer#token=") -or ([uri]$link).Query) { throw 'Recovery token used an unexpected origin or appeared in the query.' }
$token=([uri]$link).Fragment.Substring(7)

Check (Post 'forgot-password' @{email=$customer} (Session)) 202 'Repeat request remains generic'
if ((ReadLink $customer) -ne $link) { throw 'An immediate duplicate replaced the existing link.' }
'PASS: Per-account cooldown preserves the active link'
Check (Post 'reset-password' @{token=$token;password=$newPassword} (Session) $foreign) 403 'Foreign origin cannot reset password'
$weak=Post 'reset-password' @{token=$token;password='alllowercasetest'} (Session)
Check $weak 400 'Identity policy rejects weak password'
if (($weak.Content|ConvertFrom-Json).code -eq 'invalid_link') { throw 'Valid link was lost on weak password.' }

$endpoint="$base/api/auth/reset-password"
$body=@{token=$token;password=$newPassword}|ConvertTo-Json -Compress
$statuses=1,2|ForEach-Object -Parallel {
    (Invoke-WebRequest $using:endpoint -Method POST -Headers $using:h -ContentType 'application/json' -Body $using:body -NoProxy -SkipHttpErrorCheck).StatusCode
} -ThrottleLimit 2
if (($statuses | Sort-Object) -join ',' -ne '204,400') { throw "Unexpected concurrent reset statuses: $statuses" }
'PASS: Two simultaneous requests consume the recovery token only once'
Check (SessionInfo $oldSession) 401 'Previous session is revoked'
Check (Login $customer $oldPassword (Session)) 401 'Old password no longer works'
$customerSession=Session
Check (Login $customer $newPassword $customerSession) 200 'New password works'
Check (Post 'change-password' @{currentPassword=$newPassword;newPassword=$oldPassword} $customerSession) 204 'Customer fixture password restored'

$admin='admin@example.invalid'
$env:StaffMfa__Email=$admin
$command=if($ReplaceExistingMfa){'--replace-staff-mfa'}else{'--issue-staff-mfa'}
$enrollment=LocalCommand $command '^[A-Za-z0-9_-]{24}$'
$staff=Session
Check (Login $admin $oldPassword $staff) 202 'Staff password starts MFA'
$r=Post 'mfa-enroll' @{code=$enrollment} $staff
Check $r 200 'Enable the fixture authenticator'
$setup=$r.Content|ConvertFrom-Json
Add-Type -Path (Join-Path (Resolve-Path 'apps/api/bin/Debug/net10.0').Path 'Otp.NET.dll')
$totp=[OtpNet.Totp]::new([OtpNet.Base32Encoding]::ToBytes($setup.setupKey),30,[OtpNet.OtpHashMode]::Sha1,6,$null)
$r=Post 'mfa-verify' @{code=$totp.ComputeTotp();recovery=$false} $staff
Check $r 200 'Enroll and sign in with MFA'
$backup=($r.Content|ConvertFrom-Json).recoveryCodes
$pending=Session
Check (Login $admin $oldPassword $pending) 202 'Start another MFA challenge before reset'
Check (Post 'forgot-password' @{email=$admin} (Session)) 202 'Staff recovery request accepted'
$staffToken=([uri](ReadLink $admin)).Fragment.Substring(7)
$recoveredSession=Session
Check (Post 'reset-password' @{token=$staffToken;password=$newPassword} $recoveredSession) 204 'Reset staff password'
Check (SessionInfo $recoveredSession) 401 'Reset does not create a session'
Check (SessionInfo $staff) 401 'Previous staff session is revoked'
Check (Post 'mfa-verify' @{code=$backup[0];recovery=$true} $pending) 401 'Old pending MFA challenge is revoked'
$r=Login $admin $newPassword $recoveredSession
Check $r 202 'New staff password still requires MFA'
if (($r.Content|ConvertFrom-Json).next -ne 'verify') { throw 'Existing authenticator was reset.' }
Check (Post 'mfa-verify' @{code=$backup[0];recovery=$true} $recoveredSession) 200 'Existing backup code still works'
Check (Post 'change-password' @{currentPassword=$newPassword;newPassword=$oldPassword} $recoveredSession) 204 'Staff fixture password restored'
