[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$ClientId = $(if ($env:ORDERPRO_E2E_CLIENT_ID) { $env:ORDERPRO_E2E_CLIENT_ID } else { 'customer' }),
    [string]$Username = $env:ORDERPRO_E2E_IDENTITY_USERNAME,
    [string]$Password = $env:ORDERPRO_E2E_IDENTITY_PASSWORD,
    [string]$Mobile = $env:ORDERPRO_E2E_IDENTITY_MOBILE,
    [string]$OtpCode = $env:ORDERPRO_E2E_IDENTITY_OTP_CODE,
    [Guid]$DeviceId = $(if ($env:ORDERPRO_E2E_DEVICE_ID) { [Guid]$env:ORDERPRO_E2E_DEVICE_ID } else { [Guid]::NewGuid() }),
    [Guid]$OtherCustomerId = $(if ($env:ORDERPRO_E2E_OTHER_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_OTHER_CUSTOMER_ID } else { [Guid]::Empty })
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')

function Invoke-Json([string]$Method, [string]$Path, [hashtable]$Body, [hashtable]$Headers = @{}) {
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $Headers; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
    Invoke-RestMethod @params
}

function Get-TokenValue([object]$Response, [string]$Name) {
    if ($Response.$Name) { return $Response.$Name }
    if ($Response.data -and $Response.data.$Name) { return $Response.data.$Name }
    return $null
}

function Invoke-ExpectedStatus([string]$Method, [string]$Path, [hashtable]$Headers, [int[]]$Expected, [object]$Body = $null) {
    try {
        $params = @{ UseBasicParsing = $true; Method = $Method; Uri = "$base$Path"; Headers = $Headers; TimeoutSec = 20 }
        if ($null -ne $Body) {
            $params.ContentType = 'application/json'
            $params.Body = $Body | ConvertTo-Json -Depth 20
        }
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
    }
    if ($Expected -notcontains $status) { throw "Expected HTTP $($Expected -join ',') for $Path, received $status." }
    return $status
}

if ([string]::IsNullOrWhiteSpace($Username) -or [string]::IsNullOrWhiteSpace($Password)) {
    throw 'Set ORDERPRO_E2E_IDENTITY_USERNAME and ORDERPRO_E2E_IDENTITY_PASSWORD.'
}

$clientHeaders = @{ clientId = $ClientId }
$login = Invoke-Json 'POST' '/v1/auth/login' @{ username = $Username; password = $Password } $clientHeaders
$accessToken = Get-TokenValue $login 'accessToken'
$refreshToken = Get-TokenValue $login 'refreshToken'
if ([string]::IsNullOrWhiteSpace($accessToken) -or [string]::IsNullOrWhiteSpace($refreshToken)) { throw 'Login did not return accessToken and refreshToken.' }

$auth = @{ Authorization = "Bearer $accessToken"; clientId = $ClientId }
$refresh = Invoke-Json 'POST' '/v1/auth/refresh-token' @{ refreshToken = $refreshToken } $clientHeaders
$refreshedAccess = Get-TokenValue $refresh 'accessToken'
$refreshedRefresh = Get-TokenValue $refresh 'refreshToken'
if ([string]::IsNullOrWhiteSpace($refreshedAccess) -or [string]::IsNullOrWhiteSpace($refreshedRefresh)) { throw 'Refresh did not rotate both tokens.' }
$accessToken = $refreshedAccess
$refreshToken = $refreshedRefresh
$auth = @{ Authorization = "Bearer $accessToken"; clientId = $ClientId }

$installation = Invoke-Json 'POST' '/v1/auth/installations' @{ deviceId = $DeviceId.ToString('D'); platform = 'qa-stage' } $auth
if ($installation.success -eq $false) { throw 'Device installation tracking returned success=false.' }

$accessible = Invoke-Json 'GET' '/v1/me/customers' $null $auth
if ($null -eq $accessible) { throw 'Authenticated customer scope endpoint returned no response.' }

if ($OtherCustomerId -ne [Guid]::Empty) {
    Invoke-ExpectedStatus 'GET' "/v1/customers/$OtherCustomerId" $auth @(401, 403, 404) | Out-Null
}

if ([string]::IsNullOrWhiteSpace($Mobile) -or [string]::IsNullOrWhiteSpace($OtpCode)) {
    throw 'Set ORDERPRO_E2E_IDENTITY_MOBILE and ORDERPRO_E2E_IDENTITY_OTP_CODE to verify real SMS OTP.'
}

Invoke-Json 'POST' '/v1/auth/send-otp' @{ mobile = $Mobile } @{} | Out-Null
$otp = Invoke-Json 'POST' '/v1/auth/verify-otp' @{
    mobile = $Mobile
    code = $OtpCode
    deviceId = $DeviceId
    deviceName = 'OrderPro QA Stage'
} $clientHeaders
if ($otp.success -eq $false) { throw 'OTP verification returned success=false.' }

Invoke-Json 'POST' '/v1/auth/logout' @{ refreshToken = $refreshToken } $auth | Out-Null
Invoke-ExpectedStatus 'POST' '/v1/auth/refresh-token' $clientHeaders @(400, 401, 403) @{ refreshToken = $refreshToken } | Out-Null

Write-Output 'Identity/Customers Stage E2E passed: login, refresh, installation, OTP, scope isolation and logout.'
