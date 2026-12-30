param(
    [Parameter(Mandatory)][string[]]$InputDirectories,
    [Parameter(Mandatory)][string]$OutputCsv
)
$ErrorActionPreference='Stop'
$all = [System.Collections.Generic.List[object]]::new()
foreach($dir in $InputDirectories) {
    $samples = @(Get-Content (Join-Path $dir 'samples.jsonl') | ForEach-Object {$_ | ConvertFrom-Json})
    $xeFile = Join-Path $dir 'sql-metrics.csv'
    $xe = @{}
    if(Test-Path $xeFile){
        Get-Content $xeFile | Where-Object {$_ -notmatch '^[-,]+$'} | ConvertFrom-Csv | ForEach-Object {
            if($_.sample_id -match '^\d+$'){$xe[[int]$_.sample_id]=$_}
        }
    }
    $j=0
    foreach($s in $samples){
        $stats=$null
        if($s.startUtc){$stats=$xe[$j];$j++}
        $sqlCount=0; $inspect=0; $reserve=0; $complete=0; $release=0; $idemMs=0; $vendorRead=0; $physicalReservations=0; $batchCalls=0; $batchCandidates=0; $deferred=0; $storeReplay=0; $storeConflict=0; $incomplete=0; $reserved=0
        if($s.sql){foreach($entry in $s.sql.psobject.Properties){
            if($entry.Name -ne 'commandError'){$sqlCount+=$entry.Value.count}
            if($entry.Name -in 'reserve','reserveBatch'){$physicalReservations+=$entry.Value.count}
            if($entry.Name -in 'vendorMapping','vendorMappingRead'){$vendorRead+=$entry.Value.count}
        }}
        if($s.store){foreach($entry in $s.store.psobject.Properties){
            $count=[long]$entry.Value.count;$idemMs+=[double]$entry.Value.ms
            switch -Wildcard ($entry.Name){
                'inspect:*' {$inspect+=$count}
                'reserve:*' {$reserve+=$count}
                'reserveBatch' {$batchCalls+=$count}
                'reserveItem:*' {$batchCandidates+=$count}
                'reserveItem:Deferred' {$deferred+=$count}
                'reserveItem:Replay' {$storeReplay+=$count}
                'reserveItem:Conflict' {$storeConflict+=$count}
                'reserveItem:Incomplete' {$incomplete+=$count}
                'reserveItem:Reserved' {$reserved+=$count}
                'reserve:Replay' {$storeReplay+=$count}
                'reserve:Conflict' {$storeConflict+=$count}
                'reserve:Incomplete' {$incomplete+=$count}
                'reserve:Reserved' {$reserved+=$count}
                'complete' {$complete+=$count}
                'release' {$release+=$count}
            }
        }}
        $all.Add([pscustomobject]@{
            directory=$dir;instrumentation=if($s.efDetectChanges){'filtered'}elseif($null -ne $s.clientRoundTrips){'unfiltered-client'}else{'unfiltered'};operation=$s.operation;scenario=$s.scenario;size=$s.size;iteration=$s.iteration;parallel=$s.parallel
            verified=$s.verified;error=if($s.executionError){$s.executionError}else{$s.error}
            failedRequests=$s.failedRequests;ms=$s.ms;itemsPerSecond=$s.itemsPerSecond
            succeeded=$s.succeeded;rejected=$s.rejected;sqlCommands=if($s.startUtc){$sqlCount}else{$null}
            clientRoundTrips=$s.clientRoundTrips;xeRequests=$stats.requests;sqlCpuUs=$stats.cpu_us;sqlDurationUs=$stats.duration_us;logicalReads=$stats.logical_reads;sqlWrites=$stats.writes
            inspections=if($s.startUtc){$inspect}else{$null};reservations=if($s.startUtc){$reserve}else{$null}
            reservationSqlCommands=if($s.startUtc){$physicalReservations}else{$null}
            reservationBatchCalls=$batchCalls;reservationBatchCandidates=$batchCandidates;deferredReservations=$deferred
            completed=if($s.startUtc){$complete}else{$null};released=if($s.startUtc){$release}else{$null}
            reserved=$reserved;committedReplay=$storeReplay;conflict=$storeConflict;incomplete=$incomplete
            idempotencyStoreMs=$idemMs;vendorMappingCommands=$vendorRead
            transactions=if($s.startUtc){@($s.transactionMs).Count}else{$null}
            transactionTotalMs=if($s.startUtc){($s.transactionMs|Measure-Object -Sum).Sum}else{$null}
            transactionMaxMs=if($s.startUtc){($s.transactionMs|Measure-Object -Maximum).Maximum}else{$null}
            lockWaitMs=if($s.sqlCounterDelta){$s.sqlCounterDelta[0]}else{$null}
            writeLogWaitMs=if($s.sqlCounterDelta){$s.sqlCounterDelta[1]}else{$null}
            logFileBytes=if($s.sqlCounterDelta){$s.sqlCounterDelta[2]}else{$null}
            deadlocks=if($s.sqlCounterDelta){$s.sqlCounterDelta[3]}else{$null}
            allocatedBytes=$s.bytes;gc0=if($s.gcDelta){$s.gcDelta[0]}else{$null};gc1=if($s.gcDelta){$s.gcDelta[1]}else{$null};gc2=if($s.gcDelta){$s.gcDelta[2]}else{$null}
            peakTracked=$s.peakTracked;detectChangesCount=$s.efDetectChanges.count;detectChangesMs=$s.efDetectChanges.ms;pricingCalls=$s.pricingCalls;receiptCount=$s.receiptCount;outboxCount=$s.outboxCount
        })
    }
}
$all | Export-Csv -Encoding utf8 $OutputCsv
$all | Group-Object size,operation,scenario,parallel,verified | Sort-Object Name | Select-Object Name,Count
