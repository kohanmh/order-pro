# Customers Import benchmark (IDEM-FINAL-01A)

## IDEM-PERF-01 concurrency regression

From the repository root, build the current Release IntegrationTests project, then run

```powershell
dotnet build src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/OrderPro.Modules.Customers.IntegrationTests.csproj -c Release --no-restore
& src/Modules/Customers/tests/benchmarks/Run-ImportBenchmark.ps1 -VerifyConcurrency
```

This mode checks transaction lock ownership and release on a separate connection,
then requires 72 distinct samples covering three operations, 200 and 1000 items,
1/2/4 callers and four contention modes. It fails on missing samples, failed
requests, invalid committed state or any deadlock counter increase, including a
victim that succeeded on retry. Both competing vendor payloads now use a valid
vendor and differ by mapping ID. Compare that scenario separately from older
runs where the alternate payload could fail vendor validation.

The original CSV had 18 failed samples among 48 multi-caller runs (7 customer,
9 store, 2 vendor). Another 28 successful samples recorded deadlocks. Of 73
archived graphs, 33 contained both a business PK and the receipt unique index,
four only the receipt index and 36 only business indexes. The graph capture
and sample counters have different windows. Serializable reads held shared
key ranges while peers attempted inserts or waited on receipt reservations.

Each import write transaction now takes an exclusive SQL application lock
scoped to the current database and module schema before its first data read.
The lock is transaction-owned, including on retry. Customer and store imports
release it between 200-item chunks. Vendor import retains one transaction.
Pricing and preflight remain outside. No other writers participate. Monitor
lock waits, timeout failures (60 second lock budget), transaction duration
and throughput even for independent requests, which now queue during writes.
Re-run after all application instances have the change. Mixed versions do
not coordinate reliably.

Run only against the disposable SQL Server created by the runner. It uses the
actual Customers Bootstrapper, DI, MediatR, shared persistence, migrated schema,
and the authenticated synthetic Pricing PublicApi adapter, with no HTTP or RabbitMQ.

From the repository root (PowerShell):

```powershell
dotnet build OrderPro.slnx -c Release --no-restore
& src/Modules/Customers/tests/benchmarks/Run-ImportBenchmark.ps1 -Sizes '200' -Repeats 3
# After checking 200-item results:
& src/Modules/Customers/tests/benchmarks/Run-ImportBenchmark.ps1 -Sizes '1,100,201,1000' -Repeats 3
& src/Modules/Customers/tests/benchmarks/Run-ImportBenchmark.ps1 -Sizes '5000' -Repeats 3
```

Arguments: Sizes (validated by production MediatR pipeline), Repeats, Operations
(customer,store,vendor), Scenarios (fresh,replay,conflict,mixed,duplicate,partial,
distinct,archive,archiveMixed,concurrency), OutputDirectory (new directory).
Concurrency scenarios are sampled once at 200/1000 with 1/2/4 concurrent requests.
The runner owns its uniquely named SQL container; it never uses application
connection strings. It waits for SQL readiness, starts Extended Events, and
stops only the container it created. The test fixture creates a uniquely named
migrated database per operation/size; it resets synthetic rows outside timing,
warms the real handler, and drops the database in finally. Do not manually set
the opt-in variables against a shared SQL Server.

Raw samples.jsonl includes success/failure evidence, duration, SqlClient
diagnostic command groups, measured ServerRoundtrips (provider counter), scoped
store decorator counts/timings, EF transactions and tracker events, process
allocations and GC deltas, server-wide lock/log waits and deadlock counters,
database log file bytes written, and Pricing lookup count. sql-metrics.csv
contains server-completed RPC/batch counts, CPU, logical reads and writes for
recorded database/time windows from SQL Extended Events; sample_id is the
zero-based index among samples that have startUtc. Check dropped_event_count in
cleanup-xe.txt. A successful xUnit harness does NOT imply all samples passed:
inspect verified, error and executionError in each raw row.

Run Summarize-ImportBenchmark.ps1 with InputDirectories (the exact run
directories) and OutputCsv to join raw metrics. SQL durations sum over
commands, and store durations include SQL and client-side work; they overlap,
so must not be added to wall time. Cumulative waits are not wall time. Allocation
counts are process-wide and include profiling overhead, not retained memory.
Report medians/ranges for n=3 and sample counts; do not infer request P99.
Use identical instrumentation for comparisons; historic or uninstrumented
workload claims require their own evidence. No production bypass or mutation
of schema/business behavior is part of this harness.
