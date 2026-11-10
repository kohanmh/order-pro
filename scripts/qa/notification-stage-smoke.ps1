[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$UserId = $(if ($env:ORDERPRO_E2E_NOTIFICATION_USER_ID) { [Guid]$env:ORDERPRO_E2E_NOTIFICATION_USER_ID } else { [Guid]::Empty }),
    [string]$Mobile = $env:ORDERPRO_E2E_NOTIFICATION_MOBILE,
    [string]$Email = $env:ORDERPRO_E2E_NOTIFICATION_EMAIL,
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $UserId -eq [Guid]::Empty -or [string]::IsNullOrWhiteSpace($Mobile) -or [string]::IsNullOrWhiteSpace($Email)) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, ORDERPRO_E2E_NOTIFICATION_USER_ID, ORDERPRO_E2E_NOTIFICATION_MOBILE and ORDERPRO_E2E_NOTIFICATION_EMAIL.'
}

$headers = @{ Authorization = "Bearer $AccessToken" }
$base = $BaseUrl.TrimEnd('/')
$correlation = "qa-notification-$([Guid]::NewGuid().ToString('N'))"

function Send-Notification([string]$Channel, [hashtable]$Body) {
    $payload = $Body | ConvertTo-Json -Depth 10
    Invoke-RestMethod -Method Post -Uri "$base/v1/notification/$Channel" -Headers $headers -ContentType 'application/json' -Body $payload
}

$smsResult = Send-Notification 'sms' @{
    userIds = @($UserId)
    mobiles = @($Mobile)
    message = 'OrderPro Stage notification smoke test'
    correlationId = "$correlation-sms"
    idempotencyKey = "$correlation-sms"
    purpose = 1
}
$pushResult = Send-Notification 'push' @{
    userIds = @($UserId)
    title = 'OrderPro Stage smoke test'
    body = 'Push delivery verification'
    correlationId = "$correlation-push"
    idempotencyKey = "$correlation-push"
    purpose = 1
}
$emailResult = Send-Notification 'email' @{
    userIds = @($UserId)
    emails = @($Email)
    subject = 'OrderPro Stage smoke test'
    body = 'Email delivery verification'
    correlationId = "$correlation-email"
    idempotencyKey = "$correlation-email"
    purpose = 1
}

function Get-Queued([object]$Result) {
    if ($null -ne $Result -and $null -ne $Result.queued) { return [int]$Result.queued }
    return 0
}

if ((Get-Queued $smsResult) -lt 1) {
    throw "SMS was not queued. Provider configuration or recipient resolution is invalid. Response: $($smsResult | ConvertTo-Json -Compress)"
}

if ((Get-Queued $pushResult) -lt 1) {
    throw "Push was not queued. A valid active device subscription and valid Web Push keys are required. Response: $($pushResult | ConvertTo-Json -Compress)"
}

if ((Get-Queued $emailResult) -lt 1) {
    throw "Email was not queued. Provider configuration or recipient resolution is invalid. Response: $($emailResult | ConvertTo-Json -Compress)"
}

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$expectedCorrelations = @("$correlation-sms", "$correlation-push", "$correlation-email")
$matched = @()
do {
    Start-Sleep -Seconds 3
    $matched = @()
    foreach ($expectedCorrelation in $expectedCorrelations) {
        $encodedCorrelation = [Uri]::EscapeDataString($expectedCorrelation)
        $rows = Invoke-RestMethod -Method Get -Uri "$base/v1/notification/admin/deliveries?page=1&pageSize=50&correlationId=$encodedCorrelation" -Headers $headers
        $items = if ($rows.items) { @($rows.items) } elseif ($rows.data.items) { @($rows.data.items) } else { @() }
        $matched += @($items | Where-Object { $_.correlationId -eq $expectedCorrelation })
    }
} while ($matched.Count -lt 3 -and (Get-Date) -lt $deadline)

$failed = @($matched | Where-Object { $_.status -ne 'Sent' })
if ($matched.Count -lt 3 -or $failed.Count -gt 0) {
    $summary = ($matched | ForEach-Object { "$($_.channel)=$($_.status)" }) -join ', '
    throw "Notification Stage smoke failed. Observed: $summary"
}

Write-Output "Notification Stage smoke passed for SMS, Push and Email. Correlation=$correlation"
