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
    Invoke-RestMethod -Method Post -Uri "$base/v1/notification/$Channel" -Headers $headers -ContentType 'application/json' -Body $payload | Out-Null
}

Send-Notification 'sms' @{
    userIds = @($UserId)
    mobiles = @($Mobile)
    message = 'OrderPro Stage notification smoke test'
    correlationId = "$correlation-sms"
    idempotencyKey = "$correlation-sms"
    purpose = 1
}
Send-Notification 'push' @{
    userIds = @($UserId)
    title = 'OrderPro Stage smoke test'
    body = 'Push delivery verification'
    correlationId = "$correlation-push"
    idempotencyKey = "$correlation-push"
    purpose = 1
}
Send-Notification 'email' @{
    userIds = @($UserId)
    emails = @($Email)
    subject = 'OrderPro Stage smoke test'
    body = 'Email delivery verification'
    correlationId = "$correlation-email"
    idempotencyKey = "$correlation-email"
    purpose = 1
}

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
do {
    Start-Sleep -Seconds 3
    $rows = Invoke-RestMethod -Method Get -Uri "$base/v1/notification/admin/deliveries?page=1&pageSize=50&correlationId=$correlation" -Headers $headers
    $items = if ($rows.items) { @($rows.items) } elseif ($rows.data.items) { @($rows.data.items) } else { @() }
    $matched = @($items | Where-Object { $_.correlationId -like "$correlation-*" })
} while ($matched.Count -lt 3 -and (Get-Date) -lt $deadline)

$failed = @($matched | Where-Object { $_.status -ne 'Sent' })
if ($matched.Count -lt 3 -or $failed.Count -gt 0) {
    $summary = ($matched | ForEach-Object { "$($_.channel)=$($_.status)" }) -join ', '
    throw "Notification Stage smoke failed. Observed: $summary"
}

Write-Output "Notification Stage smoke passed for SMS, Push and Email. Correlation=$correlation"
