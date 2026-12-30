using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MediatR;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static readonly int[] BenchmarkParallelism = [1, 2, 4];
    private static readonly string[] BenchmarkConcurrencyModes = ["independent", "identical", "conflicting", "overlap"];
    [Fact]
    public async Task IdemFinal01A_import_benchmark()
    {
        string? output = Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_OUTPUT");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(output), "Opt-in disposable SQL benchmark only.");
        Assert.True(Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_ISOLATED") == "1");
        string path = Path.GetFullPath(output);
        var metrics = new ImportBenchmarkMetrics();
        var pricing = new ImportBenchmarkPricing();
        using IDisposable diagnostics = DiagnosticListener.AllListeners.Subscribe(metrics);
        using var meter = new MeterListener();
        meter.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "OrderPro.ModuleMessaging" &&
                instrument.Name is "orderpro.idempotency.execution.outcomes" or "orderpro.idempotency.execution.duration")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meter.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            if (!metrics.Active)
            {
                return;
            }
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                if (tag.Key == "outcome" && tag.Value is string outcome)
                {
                    metrics.IdempotencyOutcomes.AddOrUpdate(outcome, value, (_, old) => old + value);
                    if (outcome == "inspect_batch_attempt") { metrics.RecordBatchApiCalls(value); }
                }
            }
        });
        meter.SetMeasurementEventCallback<double>((_, value, _, _) =>
        {
            if (metrics.Active) { metrics.ExecutionDurationMs.Enqueue(value); }
        });
        meter.Start();
        int[] sizes = (Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_SIZES") ?? "200,1,100,201,1000,5000")
            .Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        int repeats = int.Parse(Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_REPEATS") ?? "3", CultureInfo.InvariantCulture);
        string[] operations = (Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_OPERATIONS") ?? "customer,store,vendor").Split(',');
        string[] scenarios = (Environment.GetEnvironmentVariable("ORDERPRO_IMPORT_BENCHMARK_SCENARIOS") ?? "fresh,replay,conflict,mixed,duplicate,partial,distinct,archive,archiveMixed,concurrency").Split(',');
        foreach (int size in sizes)
        {
            foreach (string op in operations)
            {
                await WithDatabaseAsync(async (provider, cancellationToken) =>
                {
                    await using AsyncServiceScope scope = provider.CreateAsyncScope();
                    CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                    string connection = db.Database.GetConnectionString()!;
                    await using var observer = new SqlConnection(connection);
                    await observer.OpenAsync(cancellationToken);
                    string catalog = observer.Database;
                    Assert.StartsWith("OrderProCommandTest_", catalog, StringComparison.Ordinal);
                    Assert.Empty(await db.Database.GetPendingMigrationsAsync(cancellationToken));
                    await using (SqlCommand settings = observer.CreateCommand())
                    {
                        settings.CommandText = "SELECT CONCAT(compatibility_level,'|',recovery_model_desc,'|',snapshot_isolation_state_desc,'|',is_read_committed_snapshot_on) FROM sys.databases WHERE database_id=DB_ID()";
                        object? actualSettings = await settings.ExecuteScalarAsync(cancellationToken);
                        await File.AppendAllTextAsync(path + ".settings.jsonl", JsonSerializer.Serialize(new
                        {
                            database = catalog,
                            settings = actualSettings,
                            migrations = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Count()
                        }) + Environment.NewLine, cancellationToken);
                    }
                    // Warm-up includes the real handler, validator, EF model, Dapper, and connection pool.
                    await PrepareAsync(provider, observer, pricing, op, 1, false, cancellationToken);
                    Assert.All(await RunItemsAsync(provider, op, MakeItems(op, 1, "warm", pricing), metrics, cancellationToken), x => Assert.True(x.Succeeded, x.Error));
                    for (int iteration = 0; iteration < repeats; iteration++)
                    {
                        foreach (string scenario in scenarios)
                        {
                            if ((scenario is "distinct" or "archiveMixed" or "existing" || scenario.StartsWith("distinct-", StringComparison.Ordinal)) && op != "vendor")
                            {
                                continue;
                            }
                            if (scenario == "concurrency" && (size is not (200 or 1000) || iteration != 0))
                            {
                                continue;
                            }
                            if (scenario == "concurrency")
                            {
                                foreach (int parallel in BenchmarkParallelism)
                                {
                                    foreach (string mode in BenchmarkConcurrencyModes)
                                    {
                                        await RunSampleAsync(provider, observer, pricing, metrics, path, op, size, scenario + "-" + mode, iteration, parallel, cancellationToken);
                                    }
                                }
                            }
                            else
                            {
                                await RunSampleAsync(provider, observer, pricing, metrics, path, op, size, scenario, iteration, 1, cancellationToken);
                            }
                        }
                    }
                }, services =>
                {
                    services.AddHttpContextAccessor();
                    services.AddSingleton<IPricingVendorDirectoryApi>(pricing);
                    ServiceDescriptor original = Assert.Single(services, x => x.ServiceType == typeof(IBusinessIdempotencyStore<CustomersWriteModule>));
                    services.Remove(original);
                    services.AddScoped<IBusinessIdempotencyStore<CustomersWriteModule>>(sp =>
                        new ImportBenchmarkStore((IBusinessIdempotencyStore<CustomersWriteModule>)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!), metrics));
                }, poolConnections: true, useMigrations: true);
            }
        }
    }

    private static async Task RunSampleAsync(ServiceProvider provider, SqlConnection observer, ImportBenchmarkPricing pricing,
        ImportBenchmarkMetrics metrics, string path, string op, int size, string scenario, int iteration, int parallel, CancellationToken cancellationToken)
    {
        string scenarioLabel = scenario;
        try
        {
            bool distinct = scenario == "distinct" || scenario.StartsWith("distinct-", StringComparison.Ordinal);
            if (scenario.StartsWith("distinct-", StringComparison.Ordinal))
            {
                scenario = scenario["distinct-".Length..];
            }
            int seedCount = scenario == "concurrency-independent" ? size * parallel : size;
            await PrepareAsync(provider, observer, pricing, op, seedCount, distinct, cancellationToken);
            object[] items = MakeItems(op, size, "A", pricing);
            if (scenario is "replay" or "conflict" or "archive" or "archiveMixed" or "existing")
            {
                int seed = scenario == "archiveMixed" ? size / 2 : size;
                (bool Succeeded, string? Error)[] initial = await RunItemsAsync(provider, op, items.Take(seed).ToArray(), metrics, cancellationToken);
                Assert.All(initial, x => Assert.True(x.Succeeded, x.Error));
                if (scenario == "existing")
                {
                    items = items.Select(x => ChangeKey(x, 1)).ToArray();
                }
                if (scenario == "conflict")
                {
                    items = items.Select(ChangePayload).ToArray();
                }
                if (scenario is "archive" or "archiveMixed")
                {
                    items = items.Select((x, i) => i < seed ? ArchiveItem(x) : x).ToArray();
                }
            }
            else if (scenario == "mixed")
            {
                (bool Succeeded, string? Error)[] initial = await RunItemsAsync(provider, op, items.Take(size / 2).ToArray(), metrics, cancellationToken);
                Assert.All(initial, x => Assert.True(x.Succeeded, x.Error));
            }
            else if (scenario == "duplicate" && size > 1)
            {
                // Reuse exact keys/payloads within a chunk and (201+) across chunks.
                items[1] = items[0];
                if (size > 200)
                {
                    items[200] = items[0];
                }
            }
            else if (scenario == "partial")
            {
                items = items.Select((item, i) => (i + 1) % 10 == 0 ? InvalidItem(item) : item).ToArray();
            }
            var requests = new List<object[]> { items };
            for (int i = 1; i < parallel; i++)
            {
                requests.Add(scenario switch
                {
                    "concurrency-identical" => items,
                    // Both payloads must be valid if they arrive first. A fake vendor mismatch
                    // would test business rejection instead of competing for the same key.
                    "concurrency-conflicting" => items.Select((item, index) => item is ImportStoreVendorBranchItem link
                        ? link with { Id = BenchId(13, index) } : ChangePayload(item)).ToArray(),
                    "concurrency-overlap" => items.Select(x => ChangeKey(x, i)).ToArray(),
                    _ => MakeItems(op, size, $"P{i}", pricing, i * size)
                });
            }
            string before = await StateAsync(observer, cancellationToken);
            long[] sqlBefore = await SqlCountersAsync(observer, cancellationToken);
            pricing.Calls = 0;
            metrics.Reset();
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            TimeSpan cpuBefore = process.TotalProcessorTime;
            long allocated = GC.GetTotalAllocatedBytes(true);
            int[] gc = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
            DateTime start = DateTime.UtcNow;
            metrics.Active = true;
            long timer = Stopwatch.GetTimestamp();
            // Await all requests, even if one exhausts the production retry budget.
            Task<(bool Succeeded, string? Error)[]>[] tasks = requests.Select(request => RunItemsAsync(provider, op, request, metrics, cancellationToken)).ToArray();
            Exception? executionFailure = null;
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                executionFailure = ex;
            }
            finally
            {
                metrics.Active = false;
            }
            (bool Succeeded, string? Error)[][] results = tasks.Where(x => x.IsCompletedSuccessfully).Select(x => x.Result).ToArray();
            double ms = Stopwatch.GetElapsedTime(timer).TotalMilliseconds;
            DateTime end = DateTime.UtcNow;
            long bytes = GC.GetTotalAllocatedBytes(true) - allocated;
            process.Refresh();
            double processCpuMs = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
            int[] gcDelta = [GC.CollectionCount(0)-gc[0], GC.CollectionCount(1)-gc[1], GC.CollectionCount(2)-gc[2]];
            long[] sqlAfter = await SqlCountersAsync(observer, cancellationToken);
            string after = await StateAsync(observer, cancellationToken);
            (bool Succeeded, string? Error)[] flat = results.SelectMany(x => x).ToArray();
            int succeeded = flat.Count(x => x.Succeeded);
            int rejected = flat.Length - succeeded;
            int duplicates = size switch { > 200 => 2, > 1 => 1, _ => 0 };
            int unique = scenario == "duplicate" ? size - duplicates : size;
            int expectedFailures = scenario switch { "conflict" => size, "partial" => size / 10, _ => 0 };
            long[] counts = after.Split('|').Take(7).Select(x => long.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            bool ordinary = !scenario.StartsWith("concurrency", StringComparison.Ordinal);
            int businessIndex = op switch { "customer" => 2, "store" => 3, _ => 4 };
            if (executionFailure is null && ordinary)
            {
                Assert.Equal(expectedFailures, rejected);
                Assert.Equal(size, flat.Length);
                if (scenario == "fresh" && size == 5000)
                {
                    int maxCommands = op == "vendor" ? 10 : 25;
                    Assert.Equal(maxCommands, metrics.Sql.TryGetValue("reserveBatch", out BenchCounter? reservations) ? reservations.Count : 0);
                    Assert.False(metrics.Sql.ContainsKey("reserve"));
                }
                Assert.Equal(size - expectedFailures - (size - unique) + (scenario == "conflict" ? size : 0) +
                    (scenario switch { "archive" or "existing" => size, "archiveMixed" => size / 2, _ => 0 }), counts[0]);
                if (scenario is "replay" or "conflict")
                {
                    Assert.Equal(before, after);
                    Assert.Equal(0, pricing.Calls);
                    Assert.Equal(0, metrics.PeakTrackedReceipts);
                    int expectedTransactions = op == "vendor" ? 1 : (size + 199) / 200;
                    Assert.Equal(expectedTransactions, metrics.Transactions.Count);
                    Assert.InRange(metrics.DetectChanges.Count, 0L, expectedTransactions * 8L);
                }
                long expectedBusiness = scenario switch { "archive" when op == "vendor" => 0, "archiveMixed" => size-size/2, "partial" => unique-expectedFailures, _ => unique };
                Assert.Equal(expectedBusiness, counts[businessIndex]);
                if (scenario == "archive" && op != "vendor")
                {
                    await using SqlCommand archived = observer.CreateCommand();
                    if (op == "customer")
                    {
                        archived.CommandText = "SELECT COUNT_BIG(*) FROM customers.Customers WHERE IsDeleted = 1 AND IsActive = 0";
                        Assert.Equal((long)size, Assert.IsType<long>(await archived.ExecuteScalarAsync(cancellationToken)));
                    }
                    else
                    {
                        archived.CommandText = "SELECT COUNT_BIG(*) FROM customers.Stores WHERE IsActive = 0";
                        Assert.Equal((long)size, Assert.IsType<long>(await archived.ExecuteScalarAsync(cancellationToken)));
                    }
                }
            }
            else if (executionFailure is null)
            {
                Assert.Equal(size * parallel, flat.Length);
                Assert.Equal(scenario == "concurrency-independent" ? size * parallel : size, counts[businessIndex]);
                if (scenario is "concurrency-identical" or "concurrency-independent" or "concurrency-overlap")
                {
                    Assert.Equal(size * parallel, succeeded);
                    Assert.Equal(scenario == "concurrency-identical" ? size : size * parallel, counts[0]);
                }
                if (scenario == "concurrency-conflicting")
                {
                    Assert.Equal(size, counts[0]);
                    Assert.All(flat.Where(x => !x.Succeeded), x => Assert.Equal("Customers.IdempotencyConflict", x.Error));
                    for (int index = 0; index < size; index++)
                    {
                        // A later request can win a chunk. All changed requests share one payload.
                        bool originalWon = results[0][index].Succeeded;
                        Assert.All(results.Skip(1), response => Assert.NotEqual(originalWon, response[index].Succeeded));
                    }
                }
            }
            Assert.Equal(0L, counts[1]); // incomplete
            Assert.Equal(0L, counts[5]); // duplicate Outbox IDs (unique identity check)
            Assert.Equal(0L, counts[6]); // these imports do not publish a new Outbox event
            if (scenario == "conflict")
            {
                Assert.All(flat, x => Assert.Equal("Customers.IdempotencyConflict", x.Error));
            }
            var row = new
            {
                operation = op, scenario = scenarioLabel, size, iteration, parallel, database = observer.Database,
                startUtc = start, endUtc = end, ms, itemsPerSecond = flat.Length / (ms / 1000), succeeded, rejected, bytes, gcDelta, failedRequests=tasks.Count(x=>x.IsFaulted),
                processCpuMs, allocatedBytesPerItem = flat.Length == 0 ? 0 : (double)bytes / flat.Length,
                clientRoundTrips = metrics.RoundTrips, executionError = executionFailure?.GetBaseException().Message,
                pricingCalls = pricing.Calls, sql = metrics.Sql.ToDictionary(x => x.Key, x => x.Value.Snapshot()),
                inspectionBatchApiCalls = metrics.BatchApiCalls,
                idempotencyOutcomes = metrics.IdempotencyOutcomes.ToDictionary(x => x.Key, x => x.Value),
                idempotencyExecution = new { count = metrics.ExecutionDurationMs.Count, ms = metrics.ExecutionDurationMs.Sum() },
                efSaveChanges = metrics.SaveChanges.Snapshot(),
                vendorUniquenessSql = op == "vendor" ? metrics.VendorUniquenessSql : null,
                vendorUniquenessParameters = metrics.VendorUniquenessParameters,
                businessRows = counts[businessIndex],
                store = metrics.Store.ToDictionary(x => x.Key, x => x.Value.Snapshot()),
                transactionMs = metrics.Transactions.ToArray(), peakTracked = metrics.PeakTracked,
                peakTrackedReceipts = metrics.PeakTrackedReceipts, peakTrackedNonReceipts = metrics.PeakTrackedNonReceipts,
                efDetectChanges = metrics.DetectChanges.Snapshot(),
                sqlCounterDelta = sqlAfter.Zip(sqlBefore, (a,b) => a-b).ToArray(), receiptCount=counts[0], outboxCount=counts[6],
                errors = flat.Where(x => !x.Succeeded).GroupBy(x => x.Error).ToDictionary(x => x.Key ?? "null", x => x.Count()), verified = executionFailure is null
            };
            await File.AppendAllTextAsync(path, JsonSerializer.Serialize(row) + Environment.NewLine, cancellationToken);
            Console.WriteLine($"{op} {scenario} {size} x{parallel} #{iteration}: {ms:F1}ms");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            metrics.Active = false;
            await File.AppendAllTextAsync(path, JsonSerializer.Serialize(new { operation=op, scenario=scenarioLabel,size,iteration,parallel,verified=false,error=ex.Message[..Math.Min(ex.Message.Length,1000)],exception=ex.GetType().Name }) + Environment.NewLine, cancellationToken);
            Console.WriteLine($"{op} {scenario} {size} x{parallel} FAILED: {ex.Message}");
        }
    }

    private static async Task PrepareAsync(ServiceProvider provider, SqlConnection observer, ImportBenchmarkPricing pricing,
        string op, int size, bool distinct, CancellationToken cancellationToken)
    {
        // The observer is connected ONLY to the fixture's newly migrated disposable catalog.
        Assert.StartsWith("OrderProCommandTest_", observer.Database, StringComparison.Ordinal);
        await using SqlCommand clear = observer.CreateCommand();
        clear.CommandText = """
            DELETE FROM customers.StoreVendorBranches;
            DELETE FROM customers.Stores;
            DELETE FROM customers.Customers;
            DELETE FROM customers.IdempotencyRecords;
            DELETE FROM customers.OutboxMessages;
            """;
        await clear.ExecuteNonQueryAsync(cancellationToken);
        pricing.Distinct = distinct;
        if (op == "customer")
        {
            return;
        }
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        ICustomerCommandRepository customers = services.GetRequiredService<ICustomerCommandRepository>();
        IStoreCommandRepository stores = services.GetRequiredService<IStoreCommandRepository>();
        Customer owner = NewCustomer(BenchId(1, 0));
        customers.Add(owner);
        if (op == "vendor")
        {
            for (int i = 0; i < (distinct ? size : 1); i++)
            {
                Store store = Store.Create(BenchId(2, i), owner.Id, $"Store {i}", $"S{i}", DateTime.UtcNow).Value;
                stores.Add(store);
            }
        }
        await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(cancellationToken);
    }

    private static Guid BenchId(int category, int index) => new(index+1, (short)category, 0, new byte[8]);

    private static object[] MakeItems(string op, int size, string prefix, ImportBenchmarkPricing pricing, int offset = 0) =>
        Enumerable.Range(offset,size).Select<int,object>(i => op switch
        {
            "customer" => new ImportCustomerItem(BenchId(10,i), ImportCustomerActions.Upsert, $"{prefix}:{i}", $"C{i}", $"Customer {i}"),
            "store" => new ImportStoreItem(BenchId(11,i), ImportStoreActions.Upsert, $"{prefix}:{i}", BenchId(1,0), $"Store {i}", $"C{i}"),
            _ => new ImportStoreVendorBranchItem(BenchId(12,i), ImportStoreVendorBranchActions.Upsert, $"{prefix}:{i}", BenchId(2,pricing.Distinct?i:0), BenchId(3,i), BenchId(4,i))
        }).ToArray();

    private static object ChangePayload(object item) => item switch
    {
        ImportCustomerItem x => x with { Name = x.Name + " changed" },
        ImportStoreItem x => x with { Name = x.Name + " changed" },
        ImportStoreVendorBranchItem x => x with { VendorId = BenchId(9,0) },
        _ => throw new InvalidOperationException()
    };

    private static object InvalidItem(object item) => item switch
    {
        ImportCustomerItem x => x with { Code = "C0" },
        ImportStoreItem x => x with { CustomerId = BenchId(9,0) },
        ImportStoreVendorBranchItem x => x with { VendorId = BenchId(9,0) },
        _ => throw new InvalidOperationException()
    };

    private static object ArchiveItem(object item) => item switch
    {
        ImportCustomerItem x => x with { Action = ImportCustomerActions.Archive, IdempotencyKey = x.IdempotencyKey + ":archive" },
        ImportStoreItem x => x with { Action = ImportStoreActions.Archive, IdempotencyKey = x.IdempotencyKey + ":archive" },
        ImportStoreVendorBranchItem x => x with { Action = ImportStoreVendorBranchActions.Archive, IdempotencyKey = x.IdempotencyKey + ":archive" },
        _ => throw new InvalidOperationException()
    };

    private static object ChangeKey(object item,int i) => item switch
    {
        ImportCustomerItem x => x with { IdempotencyKey = x.IdempotencyKey + ":" + i },
        ImportStoreItem x => x with { IdempotencyKey = x.IdempotencyKey + ":" + i },
        ImportStoreVendorBranchItem x => x with { IdempotencyKey = x.IdempotencyKey + ":" + i },
        _ => throw new InvalidOperationException()
    };

    private static async Task<(bool Succeeded,string? Error)[]> RunItemsAsync(ServiceProvider provider, string op, object[] items,
        ImportBenchmarkMetrics metrics, CancellationToken cancellationToken)
    {
        if (items.Length == 0)
        {
            return [];
        }
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        IHttpContextAccessor accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        HttpContext? previousContext = accessor.HttpContext;
        accessor.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, BenchId(99, 0).ToString())], "Benchmark")) };
        CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        var connection = (SqlConnection)db.Database.GetDbConnection();
        connection.StatisticsEnabled = true;
        connection.ResetStatistics();
        int tracked = 0;
        int trackedReceipts = 0;
        db.ChangeTracker.Tracked += (_, e) =>
        {
            tracked++;
            if (e.Entry.Entity is IdempotencyRecord) { trackedReceipts++; }
            metrics.Track(tracked, trackedReceipts);
        };
        db.ChangeTracker.StateChanged += (_, e) =>
        {
            if (e.NewState == EntityState.Detached)
            {
                tracked--;
                if (e.Entry.Entity is IdempotencyRecord) { trackedReceipts--; }
            }
        };
        // Clear does not emit StateChanged. Reset at the end of each transaction using diagnostic event.
        metrics.TrackerReset.Value = () => { tracked = 0; trackedReceipts = 0; };
        try
        {
            switch (op)
            {
                case "customer":
                    Result<ImportCustomersResult> c = await sender.Send(new ImportCustomersCommand(items.Cast<ImportCustomerItem>().ToArray()),cancellationToken);
                    Assert.True(c.IsSuccess,c.Error.Code);
                    return c.Value.Results.Select(x => (x.Succeeded,x.ErrorCode)).ToArray();
                case "store":
                    Result<ImportStoresResult> s = await sender.Send(new ImportStoresCommand(items.Cast<ImportStoreItem>().ToArray()),cancellationToken);
                    Assert.True(s.IsSuccess,s.Error.Code);
                    return s.Value.Results.Select(x => (x.Succeeded,x.ErrorCode)).ToArray();
                default:
                    Result<ImportStoreVendorBranchesResult> v = await sender.Send(new ImportStoreVendorBranchesCommand(items.Cast<ImportStoreVendorBranchItem>().ToArray()),cancellationToken);
                    Assert.True(v.IsSuccess,v.Error.Code);
                    return v.Value.Results.Select(x => (x.Succeeded,x.ErrorCode)).ToArray();
            }
        }
        finally
        {
            if (metrics.Active)
            {
                metrics.RecordRoundTrips(Convert.ToInt64(connection.RetrieveStatistics()["ServerRoundtrips"], CultureInfo.InvariantCulture));
            }
            metrics.TrackerReset.Value = null;
            accessor.HttpContext = previousContext;
        }
    }

    private static async Task<string> StateAsync(SqlConnection connection,CancellationToken cancellationToken)
    {
        await using SqlCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT CONCAT(
                (SELECT COUNT_BIG(*) FROM customers.IdempotencyRecords),'|',
                (SELECT COUNT_BIG(*) FROM customers.IdempotencyRecords WHERE CompletedAtUtc IS NULL),'|',
                (SELECT COUNT_BIG(*) FROM customers.Customers),'|',
                (SELECT COUNT_BIG(*) FROM customers.Stores),'|',
                (SELECT COUNT_BIG(*) FROM customers.StoreVendorBranches),'|',
                (SELECT COUNT_BIG(*)-COUNT_BIG(DISTINCT Id) FROM customers.OutboxMessages),'|',
                (SELECT COUNT_BIG(*) FROM customers.OutboxMessages),'|',
                CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,CreatedAtUtc,CompletedAtUtc,ResultVersion,ResourceId,Result FROM customers.IdempotencyRecords ORDER BY Id FOR JSON PATH)),2),'|',
                CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,RowVersion FROM customers.Customers ORDER BY Id FOR JSON PATH)),2),'|',
                CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,RowVersion FROM customers.Stores ORDER BY Id FOR JSON PATH)),2),'|',
                CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,StoreId,VendorId,VendorBranchId FROM customers.StoreVendorBranches ORDER BY Id FOR JSON PATH)),2),'|',
                CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id FROM customers.OutboxMessages ORDER BY Id FOR JSON PATH)),2))
            """;
        return (string)(await cmd.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<long[]> SqlCountersAsync(SqlConnection connection,CancellationToken cancellationToken)
    {
        await using SqlCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
            COALESCE((SELECT SUM(wait_time_ms) FROM sys.dm_os_wait_stats WHERE wait_type LIKE 'LCK_M_%'),0),
            COALESCE((SELECT SUM(wait_time_ms) FROM sys.dm_os_wait_stats WHERE wait_type='WRITELOG'),0),
            COALESCE((SELECT SUM(num_of_bytes_written) FROM sys.dm_io_virtual_file_stats(DB_ID(),NULL) v JOIN sys.database_files f ON f.file_id=v.file_id WHERE f.type=1),0),
            (SELECT SUM(cntr_value) FROM sys.dm_os_performance_counters WHERE counter_name='Number of Deadlocks/sec' AND instance_name='_Total')
            """;
        await using SqlDataReader reader=await cmd.ExecuteReaderAsync(cancellationToken);
        Assert.True(await reader.ReadAsync(cancellationToken));
        Assert.False(await reader.IsDBNullAsync(3, cancellationToken), "The SQL Server deadlock counter is unavailable.");
        return Enumerable.Range(0,4).Select(reader.GetInt64).ToArray();
    }

    private sealed class ImportBenchmarkPricing : IPricingVendorDirectoryApi
    {
        public int Calls;
        public bool Distinct {get;set;}
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken=default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds,CancellationToken cancellationToken=default)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>(vendorBranchIds.Select(id =>
            {
                int i=BitConverter.ToInt32(id.ToByteArray(),0)-1;
                return new PricingVendorBranchLookup(id,"Branch",$"B{i}",BenchId(3,i),"Vendor",true);
            }).ToArray());
        }
    }

    private sealed class ImportBenchmarkStore(IBusinessIdempotencyStore<CustomersWriteModule> inner, ImportBenchmarkMetrics metrics)
        : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        public async Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request,CancellationToken cancellationToken)
        {
            long start=Stopwatch.GetTimestamp();
            BusinessIdempotencyResult result=await inner.InspectAsync(request,cancellationToken);
            metrics.RecordStore("inspect:"+result.Status,start);
            return result;
        }
        public async Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            long start = Stopwatch.GetTimestamp();
            IReadOnlyList<BusinessIdempotencyResult> results = await inner.InspectBatchAsync(requests, cancellationToken);
            metrics.RecordStore("inspectBatch", start);
            foreach (BusinessIdempotencyResult result in results)
            {
                metrics.RecordStore("inspectItem:" + result.Status, Stopwatch.GetTimestamp());
            }
            return results;
        }
        public async Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request,CancellationToken cancellationToken)
        {
            long start=Stopwatch.GetTimestamp();
            BusinessIdempotencyResult result=await inner.ReserveAsync(request,cancellationToken);
            metrics.RecordStore("reserve:"+result.Status,start);
            return result;
        }
        public async Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            long start = Stopwatch.GetTimestamp();
            IReadOnlyList<BusinessIdempotencyResult?> results = await inner.ReserveBatchAsync(requests, cancellationToken);
            metrics.RecordStore("reserveBatch", start);
            foreach (BusinessIdempotencyResult? result in results)
            {
                metrics.RecordStore("reserveItem:" + (result?.Status.ToString() ?? "Deferred"), Stopwatch.GetTimestamp());
            }
            return results;
        }
        public void Complete(BusinessIdempotencyResult reservation,Guid resourceId,DateTime completedUtc,string? payload=null)
            => inner.Complete(reservation,resourceId,completedUtc,payload);
        public void CompleteVersioned(BusinessIdempotencyResult reservation,IdempotencyCompletion completion)
        {
            long start=Stopwatch.GetTimestamp();
            inner.CompleteVersioned(reservation,completion);
            metrics.RecordStore("complete",start);
        }
        public Guid GetOwningTransactionId()=>inner.GetOwningTransactionId();
        public async Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation,CancellationToken cancellationToken)
        {
            long start=Stopwatch.GetTimestamp();
            await inner.ReleaseFailedBatchItemAsync(reservation,cancellationToken);
            metrics.RecordStore("release",start);
        }
    }

    private sealed class ImportBenchmarkMetrics : IObserver<DiagnosticListener>,IObserver<KeyValuePair<string,object?>>
    {
        public volatile bool Active;
        public Guid? ContextFilter { get; init; }
        public string? DatabaseFilter { get; init; }
        public string? BatchInspectionSql { get; private set; }
        public string? BatchReservationSql { get; private set; }
        public string? VendorUniquenessSql { get; private set; }
        public string? LastVendorMappingSql { get; private set; }
        public int LastVendorMappingParameterCount { get; private set; }
        public int VendorUniquenessParameters { get; private set; }
        public ConcurrentDictionary<string,BenchCounter> Sql {get;}=new();
        public ConcurrentDictionary<string,BenchCounter> Store {get;}=new();
        public ConcurrentBag<double> Transactions {get;}=new();
        public ConcurrentDictionary<string, long> IdempotencyOutcomes { get; } = new();
        public ConcurrentQueue<double> ExecutionDurationMs { get; } = new();
        public AsyncLocal<Action?> TrackerReset {get;}=new();
        private readonly ConcurrentDictionary<SqlCommand,(long Start,string Category)> pending=new();
        private readonly ConcurrentDictionary<Guid,long> transactions=new();
        private readonly ConcurrentDictionary<DbContext,long> detects = new();
        public BenchCounter DetectChanges {get; private set;} = new();
        private readonly ConcurrentDictionary<DbContext, long> saves = new();
        public BenchCounter SaveChanges { get; private set; } = new();
        private int peak;
        private int peakReceipts;
        private int peakNonReceipts;
        private long roundTrips;
        private long batchApiCalls;
        public long BatchApiCalls => Interlocked.Read(ref batchApiCalls);
        public void RecordBatchApiCalls(long value) => Interlocked.Add(ref batchApiCalls, value);
        public long RoundTrips => Interlocked.Read(ref roundTrips);
        public void RecordRoundTrips(long value) => Interlocked.Add(ref roundTrips, value);
        public int PeakTracked=>peak;
        public int PeakTrackedReceipts => peakReceipts;
        public int PeakTrackedNonReceipts => peakNonReceipts;
        public void Track(int count, int receipts)
        {
            if (!Active) { return; }
            TrackMaximum(ref peak, count);
            TrackMaximum(ref peakReceipts, receipts);
            TrackMaximum(ref peakNonReceipts, count - receipts);
        }
        private static void TrackMaximum(ref int peak, int count)
        {
            int previous;
            do { previous=peak; if(count<=previous) { return; } } while(Interlocked.CompareExchange(ref peak,count,previous)!=previous);
        }
        public void Reset()
        {
            Sql.Clear(); Store.Clear(); Transactions.Clear(); pending.Clear(); transactions.Clear(); detects.Clear(); DetectChanges = new();
            saves.Clear(); SaveChanges = new(); IdempotencyOutcomes.Clear(); ExecutionDurationMs.Clear(); peak=0; peakReceipts=0; peakNonReceipts=0; roundTrips=0; batchApiCalls=0;
        }
        public void RecordStore(string category,long start)
        {
            if(Active) { Store.GetOrAdd(category,_=>new()).Add(start); }
        }
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name.StartsWith("SqlClientDiagnosticListener", StringComparison.Ordinal))
            {
                listener.Subscribe(this, name => name.Contains("WriteCommand", StringComparison.Ordinal));
            }
            else if (listener.Name == "Microsoft.EntityFrameworkCore")
            {
                listener.Subscribe(this, name => name.Contains(".Transaction.", StringComparison.Ordinal) ||
                    name.Contains(".DetectChanges", StringComparison.Ordinal) ||
                    name.Contains(".SaveChanges", StringComparison.Ordinal));
            }
        }
        public void OnNext(KeyValuePair<string,object?> value)
        {
            if(!Active || value.Value is null) { return; }
            string name=value.Key;
            if(name.Contains("WriteCommand",StringComparison.Ordinal))
            {
                if(value.Value.GetType().GetProperty("Command")?.GetValue(value.Value) is not SqlCommand command) { return; }
                if(name.EndsWith("Before",StringComparison.Ordinal))
                {
                    if (DatabaseFilter is not null && command.Connection?.Database != DatabaseFilter) { return; }
                    string sql=command.CommandText;
                    string category = Classify(sql);
                    if (category == "reserveBatch")
                    {
                        BatchReservationSql = sql;
                    }
                    if (category is "vendorUniquenessRead" or "vendorMappingRead")
                    {
                        LastVendorMappingSql = sql;
                        LastVendorMappingParameterCount = command.Parameters.Count;
                    }
                    if (category == "vendorUniquenessRead")
                    {
                        VendorUniquenessSql = sql;
                        VendorUniquenessParameters = command.Parameters.Count;
                    }
                    if (category == "inspection" && sql.Contains("OPENJSON(@json)", StringComparison.Ordinal))
                    {
                        BatchInspectionSql = sql;
                    }
                    pending[command]=(Stopwatch.GetTimestamp(),category);
                }
                else if(pending.TryRemove(command,out (long Start, string Category) p))
                {
                    Sql.GetOrAdd(p.Category,_=>new()).Add(p.Start);
                    if(name.EndsWith("Error",StringComparison.Ordinal)) { Sql.GetOrAdd("commandError",_=>new()).Add(p.Start); }
                }
            }
            else if(name.Contains(".DetectChanges",StringComparison.Ordinal))
            {
                if (value.Value.GetType().GetProperty("Context")?.GetValue(value.Value) is DbContext context)
                {
                    if (ContextFilter is Guid filter && context.ContextId.InstanceId != filter) { return; }
                    if (name.EndsWith("DetectChangesStarting", StringComparison.Ordinal))
                    {
                        detects[context] = Stopwatch.GetTimestamp();
                    }
                    else if (detects.TryRemove(context, out long start))
                    {
                        DetectChanges.Add(start);
                    }
                }
            }
            else if (name.Contains(".SaveChanges", StringComparison.Ordinal))
            {
                if (value.Value.GetType().GetProperty("Context")?.GetValue(value.Value) is DbContext context
                    && (ContextFilter is null || context.ContextId.InstanceId == ContextFilter))
                {
                    if (name.EndsWith("SaveChangesStarting", StringComparison.Ordinal))
                    {
                        saves[context] = Stopwatch.GetTimestamp();
                    }
                    else if (name.EndsWith("SaveChangesCompleted", StringComparison.Ordinal) && saves.TryRemove(context, out long started))
                    {
                        SaveChanges.Add(started);
                    }
                    else if (name.EndsWith("SaveChangesFailed", StringComparison.Ordinal) || name.EndsWith("SaveChangesCanceled", StringComparison.Ordinal))
                    {
                        saves.TryRemove(context, out _);
                    }
                }
            }
            else if(name.Contains(".Transaction.",StringComparison.Ordinal))
            {
                if(value.Value.GetType().GetProperty("TransactionId")?.GetValue(value.Value) is not Guid id) { return; }
                if(name.EndsWith("TransactionStarted",StringComparison.Ordinal)) { transactions[id]=Stopwatch.GetTimestamp(); }
                else if((name.EndsWith("TransactionCommitted",StringComparison.Ordinal)||name.EndsWith("TransactionRolledBack",StringComparison.Ordinal)||name.EndsWith("TransactionDisposed",StringComparison.Ordinal)) && transactions.TryRemove(id,out long start))
                {
                    Transactions.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    TrackerReset.Value?.Invoke();
                }
            }
        }
        private static string Classify(string sql)
        {
            if (sql.Contains("sp_getapplock", StringComparison.OrdinalIgnoreCase)) { return "applicationLock"; }
            if (sql.Contains("-- Business idempotency batch reservation", StringComparison.Ordinal)) { return "reserveBatch"; }
            if (sql.Contains("DECLARE @existing uniqueidentifier", StringComparison.Ordinal)) { return "reserve"; }
            if (sql.Contains("DELETE FROM", StringComparison.Ordinal) && sql.Contains("IdempotencyRecords", StringComparison.Ordinal)) { return "release"; }
            if (sql.Contains("UPDATE [customers].[IdempotencyRecords]", StringComparison.Ordinal)) { return "completionBatch"; }
            if (sql.Contains("IdempotencyRecords", StringComparison.Ordinal)) { return "inspection"; }
            if (sql.Contains("StoreVendorBranches", StringComparison.Ordinal) && sql.TrimStart().StartsWith("SELECT", StringComparison.Ordinal))
            {
                if (sql.Contains("WHERE [s].[StoreId] = @__storeId", StringComparison.Ordinal)
                    || sql.TrimStart().StartsWith("SELECT [s].[StoreId], [s].[VendorId]", StringComparison.Ordinal))
                {
                    return "vendorUniquenessRead";
                }
                return "vendorMappingRead";
            }
            return sql.Contains("INSERT", StringComparison.Ordinal) || sql.Contains("UPDATE", StringComparison.Ordinal) || sql.Contains("MERGE", StringComparison.Ordinal) ? "businessWrite" : "businessRead";
        }
        public void OnCompleted(){}
        public void OnError(Exception error){}
    }
    private sealed class BenchCounter
    {
        private long count;
        private long ticks;
        public void Add(long start)
        {
            Interlocked.Increment(ref count);
            Interlocked.Add(ref ticks,Stopwatch.GetTimestamp()-start);
        }
        public long Count => Interlocked.Read(ref count);
        public object Snapshot()=>new {count,ms=ticks*1000.0/Stopwatch.Frequency};
    }
}
