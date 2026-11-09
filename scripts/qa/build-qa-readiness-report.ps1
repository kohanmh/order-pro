[CmdletBinding()]
param(
    [string]$RepositoryRoot,
    [string]$FrontendRoot = 'D:\Projects\fullorderpro\Frontend',
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($RepositoryRoot)) { $RepositoryRoot = Split-Path -Parent (Split-Path -Parent $scriptRoot) }
$reportsRoot = Join-Path $scriptRoot 'reports'
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path $reportsRoot 'qa-readiness-consolidated.md' }

$fixture = Get-ChildItem -LiteralPath $reportsRoot -Filter 'qa-fixtures-*.json' -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$stage = Get-ChildItem -LiteralPath $reportsRoot -Filter 'stage-execution-*.md' -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$security = Join-Path $reportsRoot 'security-stage-latest.md'
$frontend = Join-Path $FrontendRoot 'tests\FRONTEND-QA-REPORT.md'
$catalog = Join-Path $scriptRoot 'scenario-catalog.json'
$readUtf8 = { param([string]$Path) [IO.File]::ReadAllText($Path, [Text.Encoding]::UTF8) }

$scenarioCount = if (Test-Path $catalog) { @((Get-Content $catalog -Raw | ConvertFrom-Json)).Count } else { 0 }
$fixtureEntries = if ($fixture) {
    $fixtureJson = (& $readUtf8 $fixture.FullName) | ConvertFrom-Json
    if ($null -ne $fixtureJson.entities) { @($fixtureJson.entities.PSObject.Properties).Count }
    elseif ($null -ne $fixtureJson.manifest) { @($fixtureJson.manifest).Count }
    else { 0 }
} else { 0 }

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('# OrderPro QA readiness consolidated report')
$lines.Add('')
$lines.Add("Generated UTC: $([DateTime]::UtcNow.ToString('o'))")
$lines.Add('')
$lines.Add('## Scope')
$lines.Add('')
$lines.Add('این گزارش فقط وضعیت QA/Stage را جمع می‌کند و هیچ تغییری در Production انجام نمی‌دهد.')
$lines.Add('')
$lines.Add("- سناریوهای کاتالوگ: $scenarioCount")
$lines.Add("- آیتم‌های Fixture آخر: $fixtureEntries")
$lines.Add("- Fixture: $(if ($fixture) { $fixture.Name } else { 'یافت نشد' })")
$lines.Add('')
$lines.Add('## Backend Stage evidence')
$lines.Add('')
if ($stage) { $lines.Add(((& $readUtf8 $stage.FullName)).Trim()) } else { $lines.Add('گزارش Stage یافت نشد.') }
$lines.Add('')
$lines.Add('## Frontend evidence')
$lines.Add('')
if (Test-Path $frontend) { $lines.Add(((& $readUtf8 $frontend)).Trim()) } else { $lines.Add('گزارش Frontend یافت نشد.') }
$lines.Add('')
$lines.Add('## Security evidence')
$lines.Add('')
if (Test-Path $security) { $lines.Add(((& $readUtf8 $security)).Trim()) } else { $lines.Add('گزارش Security یافت نشد.') }
$lines.Add('')
$lines.Add('## Final gate')
$lines.Add('')
$lines.Add('وضعیت کلی: `NOT READY` تا وقتی حتی یک FAIL یا BLOCKED باقی است.')
$lines | Set-Content -LiteralPath $OutputPath -Encoding utf8
Write-Output "Report: $OutputPath"
