[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SamplePath,
    [int]$MinimumP99Samples = 100
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $SamplePath)) {
    Write-Output 'BLOCKED: raw sample file is missing.'
    exit 2
}

$values = @(Get-Content -LiteralPath $SamplePath | Where-Object { $_ -match '^\d+(\.\d+)?$' } | ForEach-Object { [double]$_ } | Sort-Object)
if ($values.Count -eq 0) {
    Write-Output 'BLOCKED: raw sample file has no numeric durations.'
    exit 2
}

function Get-Percentile([double[]]$sorted, [double]$percentile) {
    if ($sorted.Count -eq 1) { return $sorted[0] }
    $rank = [Math]::Ceiling(($percentile / 100.0) * $sorted.Count) - 1
    if ($rank -lt 0) { $rank = 0 }
    if ($rank -ge $sorted.Count) { $rank = $sorted.Count - 1 }
    return $sorted[$rank]
}

$result = [ordered]@{
    sampleCount = $values.Count
    p50 = Get-Percentile $values 50
    p95 = Get-Percentile $values 95
    p99 = if ($values.Count -ge $MinimumP99Samples) { Get-Percentile $values 99 } else { $null }
    p99Conclusive = $values.Count -ge $MinimumP99Samples
}
$result | ConvertTo-Json
