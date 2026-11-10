[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$CustomerToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [string]$AdminToken = $env:ORDERPRO_E2E_ADMIN_ACCESS_TOKEN,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path $PSScriptRoot 'reports\security-stage-latest.md' }
$checks = [System.Collections.Generic.List[object]]::new()

function Invoke-StatusCheck([string]$Name, [string]$Path, [string]$Token, [int[]]$Expected, [string]$ClientId) {
    $headers = @{}
    if (-not [string]::IsNullOrWhiteSpace($Token)) { $headers.Authorization = "Bearer $Token" }
    if (-not [string]::IsNullOrWhiteSpace($ClientId)) { $headers.clientId = $ClientId }
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Method Get -Uri "$base$Path" -Headers $headers -TimeoutSec 20
        $status = [int]$response.StatusCode
    } catch {
        if ($null -ne $_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode }
        else { throw }
    }
    $ok = $Expected -contains $status
    $checks.Add([pscustomobject]@{ name = $Name; path = $Path; expected = ($Expected -join '/'); actual = $status; status = if ($ok) { 'PASS' } else { 'FAIL' } })
}

function Assert-CustomerPermissions([string]$Token) {
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Method Get -Uri "$base/v1/identity/session" -Headers @{ Authorization = "Bearer $Token"; clientId = 'customer' } -TimeoutSec 20
        $body = $response.Content | ConvertFrom-Json
        $permissions = @($body.permissions)
        $forbidden = @('driver-routes', 'invoices:read', 'finance:write', 'users-create', 'users-delete')
        $leaked = @($forbidden | Where-Object { $permissions -contains $_ })
        $checks.Add([pscustomobject]@{
            name = 'customer permission set excludes admin/driver permissions'
            path = '/v1/identity/session'
            expected = 'forbidden permissions absent'
            actual = if ($leaked.Count -eq 0) { 'absent' } else { $leaked -join ',' }
            status = if ($leaked.Count -eq 0) { 'PASS' } else { 'FAIL' }
        })
    } catch {
        $checks.Add([pscustomobject]@{ name = 'customer permission set readable'; path = '/v1/identity/session'; expected = 'HTTP 200'; actual = $_.Exception.Message; status = 'FAIL' })
    }
}

Invoke-StatusCheck 'anonymous driver routes denied' '/v1/driver/routes/' $null @(401,403) $null
Invoke-StatusCheck 'malformed bearer denied' '/v1/driver/routes/' 'not-a-jwt' @(401,403) 'customer'

if ([string]::IsNullOrWhiteSpace($CustomerToken)) {
    $checks.Add([pscustomobject]@{ name = 'customer token prerequisites'; path = ''; expected = 'token'; actual = 'missing'; status = 'BLOCKED' })
} else {
    Invoke-StatusCheck 'customer cannot access driver routes' '/v1/driver/routes/' $CustomerToken @(401,403) 'customer'
    Invoke-StatusCheck 'customer cannot access finance admin' '/v1/finance/admin/payments?limit=10' $CustomerToken @(401,403) 'customer'
    Assert-CustomerPermissions $CustomerToken
}

if ([string]::IsNullOrWhiteSpace($AdminToken)) {
    $checks.Add([pscustomobject]@{ name = 'admin positive token prerequisite'; path = '/v1/finance/admin/payments?limit=10'; expected = 'admin token'; actual = 'missing'; status = 'BLOCKED' })
} else {
    Invoke-StatusCheck 'admin can access finance admin' '/v1/finance/admin/payments?limit=10' $AdminToken @(200) 'admin'
}

$checks | Format-Table -AutoSize | Out-String | Write-Output
$reportLines = [System.Collections.Generic.List[string]]::new()
$reportLines.Add('# Security Stage Gate')
$reportLines.Add('')
$reportLines.Add("Base URL: $base")
$reportLines.Add('')
$reportLines.Add('| Check | Path | Expected | Actual | Status |')
$reportLines.Add('|---|---|---|---|---|')
foreach ($check in $checks) { $reportLines.Add("| $($check.name) | $($check.path) | $($check.expected) | $($check.actual) | $($check.status) |") }
$reportLines | Set-Content -LiteralPath $OutputPath -Encoding utf8
$failed = @($checks | Where-Object status -eq 'FAIL').Count
$blocked = @($checks | Where-Object status -eq 'BLOCKED').Count
Write-Output "Security gate summary: pass=$(@($checks | Where-Object status -eq 'PASS').Count) fail=$failed blocked=$blocked"
if ($failed -gt 0 -or $blocked -gt 0) { exit 2 }
