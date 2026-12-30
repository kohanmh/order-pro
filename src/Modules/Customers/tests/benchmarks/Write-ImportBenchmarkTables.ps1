param([Parameter(Mandatory)][string]$Csv,[Parameter(Mandatory)][string]$OutputMarkdown)
$data=@(Import-Csv $Csv)
function Median($g,[string]$property){
    $v=@($g | ForEach-Object {if($_.$property -ne '' -and $null -ne $_.$property){[double]$_.$property}} | Sort-Object)
    if($v.Count -eq 0){return 'NA'}
    if($v.Count%2 -eq 1){return [math]::Round($v[[int][math]::Floor($v.Count/2)],2)}
    return [math]::Round(($v[$v.Count/2-1]+$v[$v.Count/2])/2,2)
}
$lines=[System.Collections.Generic.List[string]]::new()
$lines.Add('## Core scenario results — median of verified samples')
$lines.Add('')
$lines.Add('Allocation MiB is total managed allocation, not resident memory. SQL trips is SqlClient ServerRoundtrips; when the client counter was unavailable, XE completed requests is separately reported. NA is not zero. Earlier 200-item instrumentation was unfiltered; 5000/calibration uses filtered diagnostics. Do not compare the two instrumentations as identical baselines.')
$lines.Add('')
$lines.Add('| Operation | Scenario | Instrumentation | Items | Verified/total | ms | items/s | SQL commands | Client trips | XE requests | Inspect | Reserve | Tx | Logical reads | SQL CPU ms | Lock wait ms | Alloc MiB | Pricing |')
$lines.Add('|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
foreach($group in ($data | Where-Object {$_.scenario -notlike 'concurrency-*'} | Group-Object operation,scenario,size,instrumentation | Sort-Object {$_.Group[0].operation},{$_.Group[0].scenario},{[int]$_.Group[0].size})){
    $g=@($group.Group | Where-Object {$_.verified -eq 'True'})
    $s=$group.Group[0]
    $cpu=Median $g sqlCpuUs
    if($cpu -ne 'NA'){$cpu=[math]::Round($cpu/1000,2)}
    $alloc=Median $g allocatedBytes
    if($alloc -ne 'NA'){$alloc=[math]::Round($alloc/1MB,2)}
    $lines.Add("| $($s.operation) | $($s.scenario) | $($s.instrumentation) | $($s.size) | $($g.Count)/$($group.Count) | $(Median $g ms) | $(Median $g itemsPerSecond) | $(Median $g sqlCommands) | $(Median $g clientRoundTrips) | $(Median $g xeRequests) | $(Median $g inspections) | $(Median $g reservations) | $(Median $g transactions) | $(Median $g logicalReads) | $cpu | $(Median $g lockWaitMs) | $alloc | $(Median $g pricingCalls) |")
}
$lines.Add('')
$lines.Add('## Bounded concurrent requests (one run per group)')
$lines.Add('')
$lines.Add('| Operation | Scenario | Items/request | Concurrent | Verified | Wall ms | Completed successes | Rejected | Failed requests | Deadlocks | Lock wait ms | Receipts |')
$lines.Add('|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|')
foreach($s in ($data | Where-Object {$_.scenario -like 'concurrency-*'} | Sort-Object operation,{[int]$_.size},scenario,{[int]$_.parallel})){
    $lines.Add("| $($s.operation) | $($s.scenario.Replace('concurrency-','')) | $($s.size) | $($s.parallel) | $($s.verified) | $($s.ms) | $($s.succeeded) | $($s.rejected) | $($s.failedRequests) | $($s.deadlocks) | $($s.lockWaitMs) | $($s.receiptCount) |")
}
$lines.Add('')
$lines.Add('### Failed samples')
$lines.Add('')
foreach($s in ($data|Where-Object {$_.verified -ne 'True'})){
    $e=($s.error -replace '\r?\n',' ' -replace '\|','/')
    $lines.Add("- $($s.operation) / $($s.scenario) / $($s.size) x $($s.parallel): $e")
}
$lines | Set-Content -Encoding utf8 $OutputMarkdown
