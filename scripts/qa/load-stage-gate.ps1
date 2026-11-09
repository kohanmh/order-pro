[CmdletBinding()]
param(
    [string]$ScriptPath,
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [int]$Vus = 5,
    [string]$Duration = '30s'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ScriptPath)) { $ScriptPath = Join-Path $PSScriptRoot 'load\assistant.k6.js' }
if (-not (Get-Command k6 -ErrorAction SilentlyContinue)) {
    Write-Output 'BLOCKED: k6 is not installed. Install k6 in the QA runner and rerun this gate.'
    exit 2
}
$required = @('ORDERPRO_E2E_ACCESS_TOKEN','ORDERPRO_E2E_CUSTOMER_ID','ORDERPRO_E2E_STORE_ID')
$missing = @($required | Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) })
if ($missing.Count -gt 0) {
    Write-Output ("BLOCKED: missing QA variables: " + ($missing -join ', '))
    exit 2
}
if (-not (Test-Path -LiteralPath $ScriptPath)) { throw "k6 script not found: $ScriptPath" }
$env:ORDERPRO_API_BASE_URL = $BaseUrl
$env:VUS = [string]$Vus
$env:DURATION = $Duration
& k6 run $ScriptPath
if ($LASTEXITCODE -ne 0) { throw "k6 exited with code $LASTEXITCODE" }
