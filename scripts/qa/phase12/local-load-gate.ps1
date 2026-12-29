[CmdletBinding()]
param(
    [string]$Target,
    [ValidateSet('catalog', 'group-price', 'checkout', 'retry')]
    [string]$Scenario,
    [ValidateSet(1, 5, 10)]
    [int]$Vus = 1,
    [string]$Duration = '15s',
    [switch]$AllowMixed
)

$ErrorActionPreference = 'Stop'

function Write-Blocked([string]$Reason) {
    Write-Output "BLOCKED: $Reason"
    exit 2
}

if ([string]::IsNullOrWhiteSpace($Target)) {
    Write-Blocked 'Phase 12 load gate requires an explicit -Target. Default execution sends no traffic.'
}

if ([string]::IsNullOrWhiteSpace($Scenario)) {
    Write-Blocked 'Phase 12 load gate requires -Scenario catalog, group-price, checkout, or retry.'
}

if ($AllowMixed) {
    Write-Blocked 'Mixed load is not enabled in the local gate. Run catalog, group-price, checkout, and retry separately.'
}

$uri = $null
if (-not [Uri]::TryCreate($Target, [UriKind]::Absolute, [ref]$uri)) {
    Write-Blocked 'Target is not an absolute URL.'
}

$allowedHosts = @('localhost', '127.0.0.1')
if ($uri.Scheme -ne 'http' -or $allowedHosts -notcontains $uri.Host) {
    Write-Blocked 'Target must be http://localhost or http://127.0.0.1. Stage, development, and production hosts are refused.'
}

if ($env:ORDERPRO_PHASE12_LOCAL_LOAD -ne '1') {
    Write-Blocked 'Set ORDERPRO_PHASE12_LOCAL_LOAD=1 only after confirming the target is an isolated local API with test doubles.'
}

if (-not (Get-Command k6 -ErrorAction SilentlyContinue)) {
    Write-Blocked 'k6 is not installed. No load was sent.'
}

$scriptName = switch ($Scenario) {
    'catalog' { 'catalog.k6.js' }
    'group-price' { 'group-price.k6.js' }
    'checkout' { 'checkout.k6.js' }
    'retry' { 'retry.k6.js' }
}
$scriptPath = Join-Path $PSScriptRoot $scriptName
if (-not (Test-Path -LiteralPath $scriptPath)) {
    Write-Blocked "k6 script not found: $scriptName"
}

$env:ORDERPRO_LOAD_TARGET = $uri.GetLeftPart([UriPartial]::Authority)
$env:ORDERPRO_LOAD_SCENARIO = $Scenario
$env:VUS = [string]$Vus
$env:DURATION = $Duration
& k6 run $scriptPath
if ($LASTEXITCODE -ne 0) {
    throw "k6 exited with code $LASTEXITCODE"
}
