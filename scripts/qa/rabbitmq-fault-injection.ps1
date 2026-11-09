[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$ComposeFile = 'D:\Projects\fullorderpro\OrderPro\compose.yaml',
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$QueueService = $(if ($env:ORDERPRO_QUEUE_SERVICE) { $env:ORDERPRO_QUEUE_SERVICE } else { 'orderpro.queue' }),
    [switch]$AllowInterruption
)

$ErrorActionPreference = 'Stop'
if (-not $AllowInterruption) {
    throw 'This test intentionally stops RabbitMQ. Re-run with -AllowInterruption on a development/stage environment.'
}

if (-not (Test-Path -LiteralPath $ComposeFile)) { throw "Compose file not found: $ComposeFile" }
$composeArgs = @('-f', $ComposeFile)
function Get-HealthResponse([string]$Url) {
    try {
        return Invoke-WebRequest -UseBasicParsing -Uri $Url -TimeoutSec 15
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        return [pscustomobject]@{ StatusCode = [int]$_.Exception.Response.StatusCode }
    }
}
try {
    docker compose @composeArgs stop $QueueService | Out-Host
    Start-Sleep -Seconds 5
    $during = Get-HealthResponse "$($BaseUrl.TrimEnd('/'))/health"
    if ($during.StatusCode -eq 200) { throw 'Health remained green while RabbitMQ was intentionally stopped.' }
}
finally {
    docker compose @composeArgs start $QueueService | Out-Host
}

Start-Sleep -Seconds 10
$after = Get-HealthResponse "$($BaseUrl.TrimEnd('/'))/health"
if ($after.StatusCode -ne 200) { throw "Health did not recover after RabbitMQ restart: HTTP $($after.StatusCode)" }
Write-Output 'RabbitMQ outage/recovery gate passed.'
