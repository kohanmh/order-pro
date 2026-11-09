[CmdletBinding()]
param(
    [string]$RepositoryRoot,
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$OutputDirectory,
    [switch]$SkipStage,
    [switch]$SkipFullRegression
)

$ErrorActionPreference = 'Stop'
$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($RepositoryRoot)) { $RepositoryRoot = Split-Path -Parent (Split-Path -Parent $scriptRoot) }
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $scriptRoot 'reports' }
$results = [System.Collections.Generic.List[object]]::new()

function Add-Result([string]$Name, [string]$Area, [string]$Kind, [string]$Status, [string]$Detail, [double]$DurationSeconds) {
    $results.Add([pscustomobject]@{
        name = $Name
        area = $Area
        kind = $Kind
        status = $Status
        detail = $Detail
        durationSeconds = [math]::Round($DurationSeconds, 2)
        timestampUtc = [DateTime]::UtcNow.ToString('o')
    })
}

function Invoke-Gate([string]$Name, [string]$Area, [string]$Kind, [scriptblock]$Action) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try {
        $output = (& $Action 2>&1 | Out-String).Trim()
        $watch.Stop()
        Add-Result $Name $Area $Kind 'PASS' (($output -split "`r?`n" | Select-Object -Last 8) -join "`n") $watch.Elapsed.TotalSeconds
    } catch {
        $watch.Stop()
        $detail = (($output -split "`r?`n" | Select-Object -Last 6) -join "`n")
        if ([string]::IsNullOrWhiteSpace($detail)) { $detail = $_.Exception.Message }
        Add-Result $Name $Area $Kind 'FAIL' $detail $watch.Elapsed.TotalSeconds
    }
}

if (-not (Test-Path -LiteralPath $RepositoryRoot)) { throw "Repository root not found: $RepositoryRoot" }
if (-not (Test-Path -LiteralPath $OutputDirectory)) { New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null }

if (-not $SkipFullRegression) {
    Invoke-Gate 'Backend regression' 'Backend' 'regression' {
        $projects = Get-ChildItem -LiteralPath (Join-Path $RepositoryRoot 'src/Modules') -Filter *.csproj -Recurse |
            Where-Object { $_.FullName -match '\\tests\\' }
        if ($projects.Count -eq 0) { throw 'No test projects were found.' }
        $failed = 0
        $summary = [System.Collections.Generic.List[string]]::new()
        foreach ($project in $projects) {
            # Build test executables when needed. This is required for the three
            # FieldSales xUnit v3 MTP projects, which do not have a VSTest DLL
            # available until their first build.
            dotnet test $project.FullName --no-restore --verbosity quiet 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { $failed++ }
            $summary.Add("$($project.BaseName): exit=$LASTEXITCODE")
        }
        if ($failed -gt 0) { throw (($summary -join '; ') + "; failedProjects=$failed") }
        "projects=$($projects.Count); " + ($summary -join '; ')
    }
}

if (-not $SkipStage) {
    $stageToken = $env:ORDERPRO_E2E_ACCESS_TOKEN
    if ([string]::IsNullOrWhiteSpace($stageToken)) {
        Add-Result 'Stage gates' 'Stage' 'stage-e2e' 'BLOCKED' 'ORDERPRO_E2E_ACCESS_TOKEN is not set; no Stage request was sent.' 0
    } else {
        $stageScripts = @(
            @{ Name = 'Catalog/Pricing/Engagement/MarketingIntel capabilities'; Area = 'Catalog/Pricing/Engagement/MarketingIntel'; File = 'catalog-pricing-engagement-intelligence-stage-e2e.ps1' },
            @{ Name = 'Health gate'; Area = 'Infrastructure'; File = 'health-gate.ps1' },
            @{ Name = 'Assistant E2E'; Area = 'Assistant'; File = 'assistant-e2e.ps1' },
            @{ Name = 'Assistant quality'; Area = 'Assistant'; File = 'assistant-quality-eval.ps1' },
            @{ Name = 'Offer to Cart'; Area = 'SalesAi/Ordering'; File = 'offer-cart-e2e.ps1' },
            @{ Name = 'Notification providers'; Area = 'Notification'; File = 'notification-stage-smoke.ps1' },
            @{ Name = 'Security surface'; Area = 'Security/Identity'; File = 'security-stage-gate.ps1' },
            @{ Name = 'Role and scope'; Area = 'Identity/Customers'; File = 'role-scope-stage-e2e.ps1' },
            @{ Name = 'Core order flow'; Area = 'Ordering/Finance/Inventory'; File = 'core-order-flow-stage-e2e.ps1' },
            @{ Name = 'FieldSales and Driver'; Area = 'FieldSales/Driver'; File = 'fieldsales-driver-stage-e2e.ps1' },
            @{ Name = 'Finance'; Area = 'Finance'; File = 'finance-stage-e2e.ps1' },
            @{ Name = 'Inventory concurrency'; Area = 'Inventory'; File = 'inventory-concurrency-stage-e2e.ps1' },
            @{ Name = 'Ordering concurrency'; Area = 'Ordering'; File = 'ordering-concurrency-stage-e2e.ps1' }
        )
        foreach ($stage in $stageScripts) {
            $path = Join-Path $PSScriptRoot $stage.File
            if (-not (Test-Path -LiteralPath $path)) {
                Add-Result $stage.Name $stage.Area 'stage-e2e' 'BLOCKED' "Script not found: $($stage.File)" 0
                continue
            }
            $required = switch ($stage.File) {
                'assistant-e2e.ps1' { @('ORDERPRO_E2E_CUSTOMER_ID','ORDERPRO_E2E_STORE_ID','ORDERPRO_E2E_PRODUCT_ID') }
                'assistant-quality-eval.ps1' { @('ORDERPRO_E2E_CUSTOMER_ID','ORDERPRO_E2E_STORE_ID') }
                'notification-stage-smoke.ps1' { @('ORDERPRO_E2E_NOTIFICATION_USER_ID','ORDERPRO_E2E_NOTIFICATION_MOBILE','ORDERPRO_E2E_NOTIFICATION_EMAIL') }
                default { @() }
            }
            $missing = @($required | Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) })
            if ($missing.Count -gt 0) {
                Add-Result $stage.Name $stage.Area 'stage-e2e' 'BLOCKED' ("Missing environment variables: " + ($missing -join ', ')) 0
                continue
            }
            Invoke-Gate $stage.Name $stage.Area 'stage-e2e' {
                & powershell -NoProfile -ExecutionPolicy Bypass -File $path -BaseUrl $BaseUrl
                if ($LASTEXITCODE -ne 0) { throw "exit=$LASTEXITCODE" }
            }
        }
    }
}

$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$jsonPath = Join-Path $OutputDirectory "readiness-$stamp.json"
$mdPath = Join-Path $OutputDirectory "readiness-$stamp.md"
$results | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $jsonPath -Encoding utf8

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('# OrderPro QA readiness report')
$lines.Add('')
$lines.Add("Generated UTC: $([DateTime]::UtcNow.ToString('o'))")
$lines.Add('')
$lines.Add('| Name | Area | Kind | Status | Detail |')
$lines.Add('|---|---|---|---|---|')
foreach ($result in $results) {
    $detail = (($result.detail -replace '\r?\n', ' ') -replace '\|', '\\|')
    $lines.Add("| $($result.name) | $($result.area) | $($result.kind) | $($result.status) | $detail |")
}
$lines | Set-Content -LiteralPath $mdPath -Encoding utf8

$pass = @($results | Where-Object status -eq 'PASS').Count
$fail = @($results | Where-Object status -eq 'FAIL').Count
$blocked = @($results | Where-Object status -eq 'BLOCKED').Count
Write-Output "Report: $mdPath"
Write-Output "JSON: $jsonPath"
Write-Output "Summary: pass=$pass fail=$fail blocked=$blocked"
if ($fail -gt 0 -or $blocked -gt 0) { exit 2 }
