[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$ClientId = $(if ($env:ORDERPRO_E2E_CLIENT_ID) { $env:ORDERPRO_E2E_CLIENT_ID } else { 'customer' }),
    [string]$Username = $env:ORDERPRO_E2E_IDENTITY_USERNAME,
    [string]$Password = $env:ORDERPRO_E2E_IDENTITY_PASSWORD,
    [string]$Mobile = $env:ORDERPRO_E2E_IDENTITY_MOBILE,
    [string]$OtpCode = $env:ORDERPRO_E2E_IDENTITY_OTP_CODE,
    [Guid]$OtherCustomerId = $(if ($env:ORDERPRO_E2E_OTHER_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_OTHER_CUSTOMER_ID } else { [Guid]::Empty }),
    [string]$ReportPath = $(if ($env:ORDERPRO_IDENTITY_REPORT_PATH) { $env:ORDERPRO_IDENTITY_REPORT_PATH } else { Join-Path $PSScriptRoot ("reports\identity-readiness-{0}.json" -f (Get-Date -Format 'yyyyMMddHHmmss')) })
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')
$checks = [System.Collections.Generic.List[object]]::new()

function Add-Check([string]$Name, [string]$Expected, [string]$Actual, [string]$Status, [string]$Detail = '') {
    $checks.Add([pscustomobject]@{ name = $Name; expected = $Expected; actual = $Actual; status = $Status; detail = $Detail })
}

function Invoke-Json([string]$Method, [string]$Path, [hashtable]$Body, [hashtable]$Headers = @{}) {
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $Headers; ContentType = 'application/json'; TimeoutSec = 20 }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
    Invoke-RestMethod @params
}

function Invoke-ExpectedStatus([string]$Method, [string]$Path, [hashtable]$Headers, [int[]]$Expected, [object]$Body = $null) {
    $params = @{ UseBasicParsing = $true; Method = $Method; Uri = "$base$Path"; Headers = $Headers; TimeoutSec = 20 }
    if ($null -ne $Body) {
        $params.ContentType = 'application/json'
        $params.Body = $Body | ConvertTo-Json -Depth 20
    }
    try {
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
        $body = if ($response.Content -is [byte[]]) { [Text.Encoding]::UTF8.GetString($response.Content) } else { [string]$response.Content }
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
        $body = ''
    }
    [pscustomobject]@{ status = $status; body = $body; expected = ($Expected -contains $status) }
}

if ([string]::IsNullOrWhiteSpace($Username) -or [string]::IsNullOrWhiteSpace($Password)) {
    throw 'Set ORDERPRO_E2E_IDENTITY_USERNAME and ORDERPRO_E2E_IDENTITY_PASSWORD.'
}

$clientHeaders = @{ clientId = $ClientId }
$login = Invoke-Json 'POST' '/v1/auth/login' @{ username = $Username; password = $Password } $clientHeaders
$accessToken = if ($login.accessToken) { $login.accessToken } else { $login.data.accessToken }
$refreshToken = if ($login.refreshToken) { $login.refreshToken } else { $login.data.refreshToken }
if ([string]::IsNullOrWhiteSpace($accessToken) -or [string]::IsNullOrWhiteSpace($refreshToken)) { throw 'Login did not return accessToken and refreshToken.' }
Add-Check 'Login' 'accessToken and refreshToken' 'both issued' 'PASS'
$invalidLogin = Invoke-ExpectedStatus 'POST' '/v1/auth/login' $clientHeaders @(400, 401, 403) @{ username = $Username; password = "$Password-invalid" }
Add-Check 'Invalid login denied' '400/401/403' "HTTP $($invalidLogin.status)" $(if ($invalidLogin.expected) { 'PASS' } else { 'FAIL' }) $invalidLogin.body

$refresh = Invoke-Json 'POST' '/v1/auth/refresh-token' @{ refreshToken = $refreshToken } $clientHeaders
$newAccessToken = if ($refresh.accessToken) { $refresh.accessToken } else { $refresh.data.accessToken }
$newRefreshToken = if ($refresh.refreshToken) { $refresh.refreshToken } else { $refresh.data.refreshToken }
if ([string]::IsNullOrWhiteSpace($newAccessToken) -or [string]::IsNullOrWhiteSpace($newRefreshToken)) { throw 'Refresh did not rotate both tokens.' }
$accessToken = $newAccessToken
$refreshToken = $newRefreshToken
Add-Check 'Refresh Token rotation' 'new access and refresh token' 'both issued' 'PASS'

$auth = @{ Authorization = "Bearer $accessToken"; clientId = $ClientId }
$deviceId = [Guid]::NewGuid()
$installation = Invoke-Json 'POST' '/v1/auth/installations' @{ deviceId = $deviceId.ToString('D'); platform = 'qa-identity-smoke' } $auth
Add-Check 'Installation tracking' 'success=true' $(if ($installation.success -eq $false) { 'success=false' } else { 'tracked' }) $(if ($installation.success -eq $false) { 'FAIL' } else { 'PASS' })
$devices = Invoke-ExpectedStatus 'GET' '/v1/auth/devices' $auth @(200)
Add-Check 'Device list' 'HTTP 200' "HTTP $($devices.status)" $(if ($devices.expected) { 'PASS' } else { 'FAIL' })
Add-Check 'Device approval and revocation' 'pending -> approved -> revoked' 'no pending QA device created' 'BLOCKED' 'A verified OTP login with a new device is required to create a Device entity.'

$scope = Invoke-Json 'GET' '/v1/me/customers' $null $auth
Add-Check 'Own customer scope' 'HTTP 200 and response' $(if ($null -ne $scope) { 'response received' } else { 'empty response' }) $(if ($null -ne $scope) { 'PASS' } else { 'FAIL' })

if ($OtherCustomerId -ne [Guid]::Empty) {
    $other = Invoke-ExpectedStatus 'GET' "/v1/customers/$OtherCustomerId" $auth @(401, 403, 404)
    Add-Check 'Customer data isolation' '401/403/404' "HTTP $($other.status)" $(if ($other.expected) { 'PASS' } else { 'FAIL' }) $other.body
}

if (-not [string]::IsNullOrWhiteSpace($Mobile)) {
    $send = Invoke-ExpectedStatus 'POST' '/v1/auth/send-otp' @{} @(200, 202, 400, 429, 503) @{ mobile = $Mobile }
    if ($send.status -in @(200, 202)) {
        Add-Check 'OTP request accepted' '200/202' "HTTP $($send.status)" 'PASS' 'HTTP acceptance does not prove SMS delivery.'
        if ([string]::IsNullOrWhiteSpace($OtpCode)) {
            Add-Check 'Real OTP verification' 'HTTP 200' 'real SMS code not supplied' 'BLOCKED' 'ORDERPRO_E2E_IDENTITY_OTP_CODE is required.'
        } else {
            $otp = Invoke-ExpectedStatus 'POST' '/v1/auth/verify-otp' $clientHeaders @(200, 201) @{ mobile = $Mobile; code = $OtpCode; deviceId = $deviceId; deviceName = 'OrderPro QA Identity' }
            Add-Check 'Real OTP verification' '200/201' "HTTP $($otp.status)" $(if ($otp.expected) { 'PASS' } else { 'FAIL' }) $otp.body
        }
    } else {
        Add-Check 'OTP request accepted' '200/202' "HTTP $($send.status)" 'BLOCKED' $send.body
        Add-Check 'Real OTP verification' 'HTTP 200' 'provider did not issue code' 'BLOCKED' 'SMS provider configuration is required.'
    }
} else {
    Add-Check 'Real OTP' 'mobile and SMS code' 'mobile/code parameters missing' 'BLOCKED' 'Set ORDERPRO_E2E_IDENTITY_MOBILE and ORDERPRO_E2E_IDENTITY_OTP_CODE.'
}

Invoke-Json 'POST' '/v1/auth/logout' @{ refreshToken = $refreshToken } $auth | Out-Null
$invalidated = Invoke-ExpectedStatus 'POST' '/v1/auth/refresh-token' $clientHeaders @(400, 401, 403) @{ refreshToken = $refreshToken }
Add-Check 'Logout and refresh invalidation' '400/401/403' "HTTP $($invalidated.status)" $(if ($invalidated.expected) { 'PASS' } else { 'FAIL' }) $invalidated.body

$overall = if (@($checks | Where-Object status -eq 'FAIL').Count -gt 0) { 'FAIL' } elseif (@($checks | Where-Object status -eq 'BLOCKED').Count -gt 0) { 'BLOCKED' } else { 'PASS' }
$result = [pscustomobject]@{
    module = 'Identity'
    baseUrl = $base
    generatedAtUtc = [DateTime]::UtcNow.ToString('o')
    overall = $overall
    checks = $checks
}
$dir = Split-Path -Parent $ReportPath
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
$result | ConvertTo-Json -Depth 8 | Set-Content -Path $ReportPath -Encoding UTF8
$markdownPath = [IO.Path]::ChangeExtension($ReportPath, '.md')
$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('# Identity Readiness Report')
$lines.Add('')
$lines.Add("- UTC time: $($result.generatedAtUtc)")
$lines.Add("- Environment: QA/Development ($base)")
$lines.Add("- Overall: **$overall**")
$lines.Add('')
$lines.Add('| Scenario | Expected | Actual | Status |')
$lines.Add('|---|---|---|---|')
foreach ($check in $checks) { $lines.Add("| $($check.name) | $($check.expected) | $($check.actual) | $($check.status) |") }
$lines.Add('')
$lines.Add('Real OTP is green only after receiving and verifying the SMS code from the provider.')
$lines | Set-Content -Path $markdownPath -Encoding UTF8

Write-Output "Identity smoke overall: $overall"
Write-Output "JSON: $ReportPath"
Write-Output "Markdown: $markdownPath"
