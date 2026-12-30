param(
    [string]$Sizes = '200,1,100,201,1000,5000',
    [int]$Repeats = 3,
    [string]$Operations = 'customer,store,vendor',
    [string]$Scenarios = 'fresh,replay,conflict,mixed,duplicate,partial,distinct,archive,archiveMixed,concurrency',
    [string]$OutputDirectory = (Join-Path $env:TEMP ('OrderPro-ImportBench-' + [Guid]::NewGuid().ToString('N'))),
    [string]$TestAssembly,
    [switch]$VerifyConcurrency
)
$ErrorActionPreference='Stop'
if ($VerifyConcurrency) {
    $Sizes = '200,1000'
    $Operations = 'customer,store,vendor'
    $Scenarios = 'concurrency'
    $Repeats = 1
}
# Runner lives in Customers/tests/benchmarks: resolve repo root via git.
$root = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
Set-Location $root
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$result = Join-Path $OutputDirectory 'samples.jsonl'
if(Test-Path $result){throw 'Output directory already contains benchmark results.'}
$name='orderpro-importbench-'+[Guid]::NewGuid().ToString('N').Substring(0,12)
$password='Test-Aa9!'+[Guid]::NewGuid().ToString('N')
$id=$null
try {
    $id=(docker run --rm -d --name $name -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e "MSSQL_SA_PASSWORD=$password" -p '127.0.0.1::1433' 'mcr.microsoft.com/mssql/server:2022-latest').Trim()
    if($LASTEXITCODE -ne 0 -or !$id){throw 'Isolated SQL startup failed'}
    $ready=$false
    for($i=0;$i -lt 60;$i++){
        docker exec $name /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -b -Q 'SET NOCOUNT ON; SELECT 1' 2>$null | Out-Null
        if($LASTEXITCODE -eq 0){$ready=$true;break}
        Start-Sleep -Seconds 2
    }
    if(!$ready){throw 'SQL readiness timeout'}
    $port=(docker port $name 1433/tcp).Trim().Split(':')[-1]
    $env:ORDERPRO_READ_TEST_SQL="Server=127.0.0.1,$port;Database=master;User ID=sa;Password=$password;TrustServerCertificate=True;Encrypt=True;Connect Timeout=10"
    $env:ORDERPRO_IMPORT_BENCHMARK_ISOLATED='1'
    $env:ORDERPRO_IMPORT_BENCHMARK_OUTPUT=$result
    $env:ORDERPRO_IMPORT_BENCHMARK_SIZES=$Sizes
    $env:ORDERPRO_IMPORT_BENCHMARK_REPEATS=[string]$Repeats
    $env:ORDERPRO_IMPORT_BENCHMARK_OPERATIONS=$Operations
    $env:ORDERPRO_IMPORT_BENCHMARK_SCENARIOS=$Scenarios
    @(
        (git rev-parse HEAD)
        (git status --short)
        (dotnet --version)
        (Get-CimInstance Win32_Processor | Select-Object Name,NumberOfLogicalProcessors | Format-List | Out-String)
        (Get-CimInstance Win32_ComputerSystem | Select-Object TotalPhysicalMemory | Format-List | Out-String)
        (docker exec $name /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -Q 'SELECT @@VERSION; SELECT cpu_count,physical_memory_kb FROM sys.dm_os_sys_info;')
    ) | Set-Content (Join-Path $OutputDirectory 'environment.txt')
    $xe=@'
CREATE EVENT SESSION [importbench] ON SERVER
ADD EVENT sqlserver.rpc_completed(SET collect_statement=(0) ACTION(sqlserver.database_name) WHERE ([sqlserver].[database_id]>(4))),
ADD EVENT sqlserver.sql_batch_completed(ACTION(sqlserver.database_name) WHERE ([sqlserver].[database_id]>(4)))
ADD TARGET package0.event_file(SET filename=N'/var/opt/mssql/log/importbench.xel',max_file_size=(128),max_rollover_files=(24))
WITH (MAX_MEMORY=8192 KB,EVENT_RETENTION_MODE=ALLOW_SINGLE_EVENT_LOSS,MAX_DISPATCH_LATENCY=1 SECONDS);
ALTER EVENT SESSION [importbench] ON SERVER STATE=START;
'@
    docker exec $name /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -b -Q $xe
    if($LASTEXITCODE -ne 0){throw 'XE start failed'}
    $project='src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/OrderPro.Modules.Customers.IntegrationTests.csproj'
    if ($VerifyConcurrency) {
        dotnet test --project $project -c Release --no-restore --no-build --filter-method '*CustomersCommandPersistenceSqlTests.Import_lock_is_exclusive_across_connections_and_released_on_commit_and_rollback' --minimum-expected-tests 1
        if ($LASTEXITCODE -ne 0) { throw 'Import transaction lock verification failed' }
    }
    if ($TestAssembly) {
        dotnet $TestAssembly -method '*CustomersCommandPersistenceSqlTests.IdemFinal01A_import_benchmark' 2>&1 |
            Tee-Object (Join-Path $OutputDirectory 'test.log')
    } else {
        dotnet test --project $project -c Release --no-restore --no-build --filter-method '*CustomersCommandPersistenceSqlTests.IdemFinal01A_import_benchmark' 2>&1 |
            Tee-Object (Join-Path $OutputDirectory 'test.log')
    }
    $testExit=$LASTEXITCODE
    docker exec $name /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -b -Q "SET NOCOUNT ON; SELECT dropped_event_count, dropped_buffer_count FROM sys.dm_xe_sessions WHERE name='importbench'; ALTER EVENT SESSION [importbench] ON SERVER STATE=STOP; SELECT COUNT(*) AS RemainingUserDatabases FROM sys.databases WHERE database_id>4;" | Tee-Object (Join-Path $OutputDirectory 'cleanup-xe.txt')
    if(Test-Path $result){
        $samples=@(Get-Content $result | ForEach-Object {$_ | ConvertFrom-Json} | Where-Object {$_.startUtc})
        if($samples.Count -gt 0){
            # Query the completed event file once, then associate events with the exact database and measured wall-time interval.
            $values=for($i=0;$i -lt $samples.Count;$i++){
                $s=$samples[$i]
                $start=([datetime]$s.startUtc).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffffff')
                $end=([datetime]$s.endUtc).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffffff')
                "($i,N'$($s.database)','$start','$end')"
            }
            $query=@"
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
CREATE TABLE #samples (sample_id int, db sysname, started datetime2(7), ended datetime2(7));
INSERT INTO #samples VALUES $($values -join ",");
SELECT CONVERT(xml,event_data) AS v INTO #raw FROM sys.fn_xe_file_target_read_file('/var/opt/mssql/log/importbench*.xel',NULL,NULL,NULL);
SELECT x.v.value('(/event/@timestamp)[1]','datetime2(7)') ts,
 x.v.value('(/event/action[@name="database_name"]/value)[1]','nvarchar(128)') db,
 x.v.value('(/event/data[@name="cpu_time"]/value)[1]','bigint') cpu_us,
 x.v.value('(/event/data[@name="duration"]/value)[1]','bigint') duration_us,
 x.v.value('(/event/data[@name="logical_reads"]/value)[1]','bigint') reads,
 x.v.value('(/event/data[@name="writes"]/value)[1]','bigint') writes
 INTO #events
FROM #raw x;
CREATE INDEX IX_events ON #events(db,ts);
SELECT s.sample_id,COUNT_BIG(e.ts) AS requests,SUM(e.cpu_us) AS cpu_us,SUM(e.duration_us) AS duration_us,SUM(e.reads) AS logical_reads,SUM(e.writes) AS writes
FROM #samples s LEFT JOIN #events e ON e.db=s.db AND e.ts BETWEEN s.started AND s.ended
GROUP BY s.sample_id ORDER BY s.sample_id;
"@
            Set-Content -Encoding utf8 (Join-Path $OutputDirectory 'aggregate.sql') $query
            docker cp (Join-Path $OutputDirectory 'aggregate.sql') "${name}:/tmp/aggregate.sql"
            docker exec $name /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -b -i /tmp/aggregate.sql -s ',' -W | Set-Content (Join-Path $OutputDirectory 'sql-metrics.csv')
            if($LASTEXITCODE -ne 0){throw 'XE aggregate failed'}
        }
    }
    if($testExit -ne 0){throw "Benchmark test process failed: $testExit"}
    if ($VerifyConcurrency) {
        $rows = @(Get-Content $result | ForEach-Object { $_ | ConvertFrom-Json })
        $seen = @{}
        foreach ($row in $rows) {
            $key = "$($row.operation)/$($row.size)/$($row.parallel)/$($row.scenario)"
            if ($seen.ContainsKey($key) -or !$row.verified -or $row.failedRequests -ne 0 -or
                $row.sqlCounterDelta.Count -ne 4 -or $row.sqlCounterDelta[3] -ne 0) {
                throw "Duplicate, failed or deadlocked sample: $key. See $result"
            }
            $seen[$key] = $true
        }
        foreach ($op in $Operations.Split(',')) {
            foreach ($size in $Sizes.Split(',')) {
                foreach ($clients in 1,2,4) {
                    foreach ($mode in 'independent','identical','conflicting','overlap') {
                        $key = "$op/$size/$clients/concurrency-$mode"
                        if (!$seen.ContainsKey($key)) { throw "Missing sample: $key" }
                    }
                }
            }
        }
        if ($seen.Count -ne 72) { throw 'Unexpected concurrency sample count' }
    }
    if(Test-Path $result){
        $failed=@(Get-Content $result | ForEach-Object {$_ | ConvertFrom-Json} | Where-Object {!$_.verified})
        if($failed.Count -gt 0){Write-Warning "$($failed.Count) measured scenarios failed verification; benchmark harness completion is not acceptance."}
    }
} finally {
    Remove-Item Env:ORDERPRO_READ_TEST_SQL,Env:ORDERPRO_IMPORT_BENCHMARK_ISOLATED,Env:ORDERPRO_IMPORT_BENCHMARK_OUTPUT,Env:ORDERPRO_IMPORT_BENCHMARK_SIZES,Env:ORDERPRO_IMPORT_BENCHMARK_REPEATS,Env:ORDERPRO_IMPORT_BENCHMARK_OPERATIONS,Env:ORDERPRO_IMPORT_BENCHMARK_SCENARIOS -ErrorAction SilentlyContinue
    if($id){
        $actual=(docker inspect --format '{{.Id}}' $name 2>$null)
        if($actual -eq $id){docker stop $name | Out-Null}
    }
    docker ps -a --filter "name=^/$name$" --format '{{.Names}}'
    Write-Output "Benchmark results: $OutputDirectory"
}
