[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$CustomerToken = $env:ORDERPRO_E2E_ROLE_TOKEN_CUSTOMER,
    [string]$VisitorToken = $env:ORDERPRO_E2E_ROLE_TOKEN_VISITOR,
    [string]$DriverToken = $env:ORDERPRO_E2E_ROLE_TOKEN_DRIVER,
    [string]$AdminToken = $env:ORDERPRO_E2E_ROLE_TOKEN_ADMIN
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')

function Check-Path([string]$Role, [string]$Token, [string]$Path, [int[]]$Expected) {
    if ([string]::IsNullOrWhiteSpace($Token)) { throw "Missing token for role '$Role'." }
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Method Get -Uri "$base$Path" -Headers @{ Authorization = "Bearer $Token"; clientId = $Role } -TimeoutSec 20
        $status = [int]$response.StatusCode
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
    }
    if ($Expected -notcontains $status) { throw "$Role calling $Path returned HTTP $status; expected $($Expected -join ',')." }
    [pscustomobject]@{ Role = $Role; Path = $Path; Status = $status }
}

$results = @()
$results += Check-Path 'customer' $CustomerToken '/v1/me/customers' @(200)
$results += Check-Path 'customer' $CustomerToken '/v1/driver/routes/' @(401, 403)
$results += Check-Path 'sales' $VisitorToken '/v1/fieldsales/weekly-plans' @(200, 403)
$results += Check-Path 'sales' $VisitorToken '/v1/finance/admin/payments?limit=10' @(401, 403)
$results += Check-Path 'driver' $DriverToken '/v1/driver/routes/' @(200, 403)
$results += Check-Path 'driver' $DriverToken '/v1/finance/admin/payments?limit=10' @(401, 403)
$results += Check-Path 'admin' $AdminToken '/v1/finance/admin/payments?limit=10' @(200)
$results += Check-Path 'admin' $AdminToken '/v1/fieldsales/admin/visits?page=1&pageSize=10' @(200)

$results
