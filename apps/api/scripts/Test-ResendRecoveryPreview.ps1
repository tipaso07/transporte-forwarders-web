# PowerShell 7. The preview handler validates the outbound request without network access.
param([Parameter(Mandatory)][string]$Psql)
$ErrorActionPreference='Stop'
$db=[System.Data.Common.DbConnectionStringBuilder]::new()
$db.psbase.ConnectionString=$env:ConnectionStrings__Portal
if ($db['Database'] -ne 'transfwd_recovery_dev' -or $db['Host'] -notin @('127.0.0.1','localhost') -or
    $env:ASPNETCORE_ENVIRONMENT -ne 'Development' -or $env:PasswordRecovery__ResendPreview -ne 'true' -or
    $env:PasswordRecovery__ResendApiKey) { throw 'Run only against the isolated preview with no Resend key.' }
$api='http://127.0.0.1:5084'
$headers=@{Origin=$env:Portal__Origin;'X-TF-Request'='portal'}
$email='operations@example.invalid'
$env:PasswordRecovery__Email=$email
$env:PGPASSWORD=[string]$db['Password']
$completed='SELECT count(*) FROM tf.audit_events a JOIN tf.identity_users u ON a."ResourceId"=u."Id" WHERE a."Action"=''auth.password.email_preview'' AND u."NormalizedEmail"=''OPERATIONS@EXAMPLE.INVALID'';'
function CountPreview {
    $value=& $Psql -h $db['Host'] -p $db['Port'] -U $db['Username'] -d $db['Database'] -tAc $completed
    if($LASTEXITCODE -ne 0){throw 'Could not verify the local audit'}
    return [int]$value
}
function Post($action,$payload) {
    Invoke-WebRequest "$api/api/v1/auth/$action" -Method POST -ContentType 'application/json' -Headers $headers -Body ($payload|ConvertTo-Json -Compress) -NoProxy -SkipHttpErrorCheck
}
$before=CountPreview
$known=Post 'forgot-password' @{email=$email}
$unknown=Post 'forgot-password' @{email='not-in-recovery@example.invalid'}
$duplicate=Post 'forgot-password' @{email=$email}
if($known.StatusCode -ne 202 -or $unknown.StatusCode -ne 202 -or $duplicate.StatusCode -ne 202 -or
    $known.Content -ne $unknown.Content -or $known.Content -ne $duplicate.Content) { throw 'Inconsistent recovery responses' }
for ($i=0;$i -lt 15 -and (CountPreview) -eq $before;$i++){Start-Sleep -Milliseconds 400}
if((CountPreview) -ne ($before+1)){throw 'Exactly one email payload should be accepted by the offline Resend handler'}
$drained='SELECT (p."DeliveryId" IS NULL AND p."ProtectedDelivery" IS NULL AND p."DeliveryAttempts"=1)::text FROM tf.password_recoveries p JOIN tf.identity_users u ON p."UserId"=u."Id" WHERE u."NormalizedEmail"=''OPERATIONS@EXAMPLE.INVALID'';'
$state=& $Psql -h $db['Host'] -p $db['Port'] -U $db['Username'] -d $db['Database'] -tAc $drained
if($LASTEXITCODE -ne 0 -or $state -ne 'true'){throw 'The completed job still contains sensitive delivery data'}
$lines=dotnet run --project apps/api/TransporteForwarders.Api.csproj --no-build --no-launch-profile -- --read-dev-password-recovery
if($LASTEXITCODE -ne 0){throw 'Local link is unavailable'}
$link=$lines | Where-Object {$_ -match '/restablecer#token=[A-Za-z0-9_-]{43}$'}|Select-Object -Last 1
if(!$link){throw 'Missing recovery link in the local mailbox'}
$probe=Post 'reset-password' @{token=([uri]$link).Fragment.Substring(7);password='weak'}
if($probe.StatusCode -ne 400 -or ($probe.Content|ConvertFrom-Json).code -eq 'invalid_link'){throw 'The preview email linked to an invalid recovery ticket'}
'PASS: One validated Resend payload, identical public responses, cleared queue, usable local link, no outbound email'
