using MediatR;
using System.Data;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Perf03_batch_reservation_defers_aliases_until_the_owner_completes_or_releases(bool rollback) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string operationName = "customers.fixture-reserve-batch";
            static IdempotencyExecution<CustomersWriteModule, Result> Operation(string key, string payload) =>
                IdempotencyExecution<CustomersWriteModule>.Receipt(
                    new(operationName, key, BusinessIdempotencyFingerprint.ComputeVersion2(payload)),
                    IdempotencyStorage.NoResponse());

            IdempotencyExecution<CustomersWriteModule, Result>[] operations =
            [
                Operation("failed-alias", "original"),
                Operation("FAILED-ALIAS", "corrected"),
                Operation("failed-alias", "corrected"),
                .. Enumerable.Range(3, IdempotencyInspectionBatch.MaxSize - 3)
                    .Select(index => Operation($"independent-{index}", "same")),
                Operation("Failed-Alias", "corrected"),
                Operation("FAILED-ALIAS", "conflicting")
            ];

            var rejected = Error.Problem("Fixture.Rejected", "Fixture rejection.");
            var outcomes = new List<IdempotencyBatchResult<Result>>();
            await using (AsyncServiceScope owner = provider.CreateAsyncScope())
            {
                IServiceProvider services = owner.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                var metrics = new ImportBenchmarkMetrics
                {
                    Active = true, ContextFilter = db.ContextId.InstanceId, DatabaseFilter = db.Database.GetDbConnection().Database
                };
                using IDisposable subscription = DiagnosticListener.AllListeners.Subscribe(metrics);
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                Result result = await transactions.ExecuteAsync(unitOfWork, async token =>
                {
                    await executor.ExecuteBatchAsync(operations, (index, _) =>
                    {
                        if (index == 0)
                        {
                            return Task.FromResult(Result.Failure(rejected));
                        }
                        Assert.DoesNotContain(index, new[] { 2, operations.Length - 2, operations.Length - 1 });
                        if (index == 1)
                        {
                            db.Add(Country.Create("Batch reservation fixture", "XQ"));
                            db.Add(new OutboxMessage
                            {
                                Id = Guid.NewGuid(), Type = "fixture.batch", Content = "{}", OccurredOnUtc = DateTime.UtcNow
                            });
                        }
                        return Task.FromResult(Result.Success());
                    }, (index, outcome) =>
                    {
                        Assert.Equal(outcomes.Count, index);
                        outcomes.Add(outcome);
                    }, token);
                    return rollback ? Result.Failure(rejected) : Result.Success();
                }, TransactionIsolation.Serializable, ct);

                Assert.Equal(!rollback, result.IsSuccess);
                Assert.Equal(operations.Length, outcomes.Count);
                Assert.Equal(rejected, outcomes[0].Outcome.Error);
                Assert.All(outcomes.Skip(1).SkipLast(1), outcome => Assert.True(outcome.Outcome.IsSuccess));
                Assert.True(outcomes[^1].Outcome.IsFailure);
                Assert.Equal(2, metrics.Sql["reserveBatch"].Count);
                string? planPath = Environment.GetEnvironmentVariable("ORDERPRO_PERF03_BATCH_PLAN");
                if (rollback && !string.IsNullOrWhiteSpace(planPath))
                {
                    await CaptureReservationPlanAsync(db, metrics.BatchReservationSql!, operationName + "-plan", planPath, ct);
                }
            }

            await using AsyncServiceScope observer = provider.CreateAsyncScope();
            CustomersDbContext reader = observer.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(rollback ? 0 : 1, await reader.Set<Country>().CountAsync(x => x.Code == "XQ", ct));
            Assert.Equal(rollback ? 0 : 1, await reader.Set<OutboxMessage>().CountAsync(x => x.Type == "fixture.batch", ct));
            IQueryable<IdempotencyRecord> receipts = reader.Set<IdempotencyRecord>().Where(x => x.OperationName == operationName);
            Assert.Equal(rollback ? 0 : IdempotencyInspectionBatch.MaxSize - 2, await receipts.CountAsync(ct));
            Assert.False(await receipts.AnyAsync(x => x.CompletedAtUtc == null, ct));
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task Perf03_scalar_and_batch_writers_share_the_same_authoritative_receipt(bool scalarWins, bool conflict) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string operation = "customers.fixture-reservation-race";
            var staged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var competing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task<Result> ExecuteAsync(bool scalar, bool first)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IdempotencyExecution<CustomersWriteModule, Result> definition = IdempotencyExecution<CustomersWriteModule>.Receipt(
                    new(operation, first ? "key" : "KEY", BusinessIdempotencyFingerprint.ComputeVersion2(!first && conflict ? "different" : "payload")),
                    IdempotencyStorage.NoResponse());
                async Task<Result> StageAsync(CancellationToken token)
                {
                    Assert.True(first, "The second writer must use the committed receipt.");
                    db.Add(Country.Create("Single authoritative mutation", "XZ"));
                    staged.SetResult();
                    await competing.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
                    return Result.Success();
                }

                return await transactions.ExecuteAsync(unitOfWork, async token =>
                {
                    if (!first)
                    {
                        competing.SetResult();
                    }
                    if (scalar)
                    {
                        return await executor.ExecuteAsync(definition, StageAsync, token);
                    }

                    Result? outcome = null;
                    await executor.ExecuteBatchAsync([definition], (_, inner) => StageAsync(inner),
                        (_, item) => outcome = item.Outcome, token);
                    return outcome!;
                }, TransactionIsolation.Serializable, ct);
            }

            Task<Result> winner = ExecuteAsync(scalarWins, first: true);
            await staged.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            Result[] outcomes = await Task.WhenAll(winner, ExecuteAsync(!scalarWins, first: false));
            Assert.True(outcomes[0].IsSuccess);
            Assert.Equal(!conflict, outcomes[1].IsSuccess);
            if (conflict)
            {
                Assert.Equal(CustomerErrors.IdempotencyConflict, outcomes[1].Error);
            }

            await using AsyncServiceScope observer = provider.CreateAsyncScope();
            CustomersDbContext reader = observer.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(1, await reader.Set<Country>().CountAsync(x => x.Code == "XZ", ct));
            IdempotencyRecord receipt = await reader.Set<IdempotencyRecord>().SingleAsync(x => x.OperationName == operation, ct);
            Assert.NotNull(receipt.CompletedAtUtc);
        });

    [Fact]
    public Task Perf03_boundary_releases_rejected_key_before_correcting_in_next_sql_batch() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string operationName = "customers.fixture-reservation-boundary";
            const string rejectedKey = "sql-boundary";
            const string correctedKey = "SQL-BOUNDARY";
            const int rejectedIndex = 499;
            const int correctedIndex = 500;
            string originalFingerprint = BusinessIdempotencyFingerprint.ComputeVersion2("original");
            string correctedFingerprint = BusinessIdempotencyFingerprint.ComputeVersion2("corrected");
            Assert.NotEqual(originalFingerprint, correctedFingerprint);
            IdempotencyExecution<CustomersWriteModule, Result> Operation(string key, string fingerprint) =>
                IdempotencyExecution<CustomersWriteModule>.Receipt(
                    new(operationName, key, fingerprint), IdempotencyStorage.NoResponse());
            IdempotencyExecution<CustomersWriteModule, Result>[] operations =
            [
                .. Enumerable.Range(0, rejectedIndex).Select(index => Operation($"sql-filler-{index}", originalFingerprint)),
                Operation(rejectedKey, originalFingerprint),
                Operation(correctedKey, correctedFingerprint)
            ];
            var rejection = Error.Problem("Fixture.RejectedBoundaryItem", "Reject the last item in the first reservation batch.");
            var rollback = Error.Problem("Fixture.RollbackBoundary", "Roll back the completed batch attempt.");

            async Task ExecuteAsync(bool commit)
            {
                await using AsyncServiceScope owner = provider.CreateAsyncScope();
                IServiceProvider services = owner.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                var metrics = new ImportBenchmarkMetrics
                {
                    Active = true, ContextFilter = db.ContextId.InstanceId, DatabaseFilter = db.Database.GetDbConnection().Database
                };
                using IDisposable subscription = DiagnosticListener.AllListeners.Subscribe(metrics);
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                int observed = 0;
                Result result = await transactions.ExecuteAsync(services.GetRequiredService<ICustomersUnitOfWork>(), async token =>
                {
                    await executor.ExecuteBatchAsync(operations, (index, _) =>
                    {
                        if (index == rejectedIndex)
                        {
                            return Task.FromResult(Result.Failure(rejection));
                        }
                        if (index == correctedIndex)
                        {
                            db.Add(Country.Create("Corrected boundary item", "XB"));
                        }
                        return Task.FromResult(Result.Success());
                    }, (index, outcome) =>
                    {
                        Assert.Equal(observed++, index);
                        if (index == rejectedIndex)
                        {
                            Assert.Equal(rejection, outcome.Outcome.Error);
                            Assert.False(outcome.RequiresCommit);
                        }
                        else
                        {
                            Assert.True(outcome.Outcome.IsSuccess);
                            Assert.True(outcome.RequiresCommit);
                        }
                    }, token);
                    return commit ? Result.Success() : Result.Failure(rollback);
                }, TransactionIsolation.Serializable, ct);

                Assert.Equal(operations.Length, observed);
                Assert.Equal(2, metrics.Sql["reserveBatch"].Count);
                Assert.False(metrics.Sql.ContainsKey("reserve"));
                if (commit)
                {
                    Assert.True(result.IsSuccess);
                }
                else
                {
                    Assert.Equal(rollback, result.Error);
                }
            }

            await ExecuteAsync(commit: false);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
                Assert.False(await db.Set<Country>().AnyAsync(row => row.Code == "XB", ct));
            });

            await ExecuteAsync(commit: true);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(1, await db.Set<Country>().CountAsync(row => row.Code == "XB" && row.Name == "Corrected boundary item", ct));
                await AssertBoundaryReceiptAsync(db, operationName, rejectedKey, correctedKey, correctedFingerprint, 500, ct);
            });
        });

    [Fact]
    public Task Perf03_boundary_customer_import_corrects_rejected_alias_in_next_business_chunk() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string rejectedKey = "customer-boundary";
            const string correctedKey = "CUSTOMER-BOUNDARY";
            ImportCustomerItem[] fillers = [.. Enumerable.Range(0, 199).Select(index =>
                new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, $"customer-{index}", $"C{index}", $"Filler {index}"))];
            var rejected = new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, rejectedKey, fillers[0].Code, "Rejected customer");
            ImportCustomerItem corrected = rejected with { IdempotencyKey = correctedKey, Code = "CORRECTED", Name = "Corrected customer" };

            ImportCustomersResult result = (await VerifyTwoImportChunksAsync(provider, new ImportCustomersCommand([.. fillers, rejected, corrected]), ct)).Value;
            Assert.Equal(201, result.Results.Count);
            Assert.All(result.Results.Take(199), item => Assert.True(item.Succeeded, item.ErrorCode));
            Assert.Equal(new ImportCustomerItemResult(rejected.Id, false, CustomerErrors.CodeAlreadyExists(rejected.Code).Code), result.Results[199]);
            Assert.Equal(new ImportCustomerItemResult(corrected.Id, true), result.Results[200]);

            string fingerprint = CustomerFingerprint(corrected);
            Assert.NotEqual(CustomerFingerprint(rejected), fingerprint);
            IdempotencyRecord? originalReceipt = null;
            byte[]? rowVersion = null;
            async Task VerifyAsync(CustomersDbContext db)
            {
                Assert.Equal(200, await db.Set<Customer>().CountAsync(ct));
                Customer persisted = await db.Set<Customer>().SingleAsync(row => row.Id == corrected.Id, ct);
                Assert.Equal((corrected.Code, corrected.Name), (persisted.Code, persisted.Name));
                Assert.Equal(fillers[0].Id, await db.Set<Customer>().Where(row => row.Code == rejected.Code).Select(row => row.Id).SingleAsync(ct));
                IdempotencyRecord receipt = await AssertBoundaryReceiptAsync(db, "customers.import-customer", rejectedKey, correctedKey, fingerprint, 200, ct);
                if (originalReceipt is not null)
                {
                    Assert.Equal((originalReceipt.Id, originalReceipt.CompletedAtUtc), (receipt.Id, receipt.CompletedAtUtc));
                    Assert.Equal(rowVersion, persisted.RowVersion);
                }
                originalReceipt = receipt;
                rowVersion = persisted.RowVersion;
            }

            await VerifyCommandStateAsync(provider, VerifyAsync);
            ImportCustomersResult replay = (await SendCommandAsync(provider, new ImportCustomersCommand([corrected, rejected]), ct)).Value;
            Assert.Collection(replay.Results,
                item => Assert.Equal(new ImportCustomerItemResult(corrected.Id, true), item),
                item => Assert.Equal(new ImportCustomerItemResult(rejected.Id, false, CustomerErrors.IdempotencyConflict.Code), item));
            await VerifyCommandStateAsync(provider, VerifyAsync);
        });

    [Fact]
    public Task Perf03_boundary_store_import_corrects_rejected_alias_in_next_business_chunk() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string rejectedKey = "store-boundary";
            const string correctedKey = "STORE-BOUNDARY";
            var ownerId = Guid.NewGuid();
            await using (AsyncServiceScope seed = provider.CreateAsyncScope())
            {
                seed.ServiceProvider.GetRequiredService<CustomersDbContext>().Add(NewCustomer(ownerId));
                await seed.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            ImportStoreItem[] fillers = [.. Enumerable.Range(0, 199).Select(index =>
                new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, $"store-{index}", ownerId, $"Filler {index}", $"S{index}"))];
            var rejected = new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, rejectedKey, Guid.NewGuid(), "Rejected store", "BOUNDARY");
            ImportStoreItem corrected = rejected with { IdempotencyKey = correctedKey, CustomerId = ownerId, Name = "Corrected store" };

            ImportStoresResult result = (await VerifyTwoImportChunksAsync(provider, new ImportStoresCommand([.. fillers, rejected, corrected]), ct)).Value;
            Assert.Equal(201, result.Results.Count);
            Assert.All(result.Results.Take(199), item => Assert.True(item.Succeeded, item.ErrorCode));
            Assert.Equal(new ImportStoreItemResult(rejected.Id, false, StoreErrors.CustomerNotFound.Code), result.Results[199]);
            Assert.Equal(new ImportStoreItemResult(corrected.Id, true), result.Results[200]);

            string fingerprint = StoreFingerprint(corrected);
            Assert.NotEqual(StoreFingerprint(rejected), fingerprint);
            IdempotencyRecord? originalReceipt = null;
            byte[]? rowVersion = null;
            async Task VerifyAsync(CustomersDbContext db)
            {
                Assert.Equal(200, await db.Set<Store>().CountAsync(ct));
                Store persisted = await db.Set<Store>().SingleAsync(row => row.Id == corrected.Id, ct);
                Assert.Equal((ownerId, corrected.Code, corrected.Name), (persisted.CustomerId, persisted.Code, persisted.Name));
                Assert.False(await db.Set<Store>().AnyAsync(row => row.CustomerId == rejected.CustomerId, ct));
                IdempotencyRecord receipt = await AssertBoundaryReceiptAsync(db, "customers.import-store", rejectedKey, correctedKey, fingerprint, 200, ct);
                if (originalReceipt is not null)
                {
                    Assert.Equal((originalReceipt.Id, originalReceipt.CompletedAtUtc), (receipt.Id, receipt.CompletedAtUtc));
                    Assert.Equal(rowVersion, persisted.RowVersion);
                }
                originalReceipt = receipt;
                rowVersion = persisted.RowVersion;
            }

            await VerifyCommandStateAsync(provider, VerifyAsync);
            ImportStoresResult replay = (await SendCommandAsync(provider, new ImportStoresCommand([corrected, rejected]), ct)).Value;
            Assert.Collection(replay.Results,
                item => Assert.Equal(new ImportStoreItemResult(corrected.Id, true), item),
                item => Assert.Equal(new ImportStoreItemResult(rejected.Id, false, CustomerErrors.IdempotencyConflict.Code), item));
            await VerifyCommandStateAsync(provider, VerifyAsync);
        });

    private static async Task<TResult> VerifyTwoImportChunksAsync<TResult>(
        ServiceProvider provider, IRequest<TResult> command, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        var metrics = new ImportBenchmarkMetrics
        {
            Active = true, ContextFilter = db.ContextId.InstanceId, DatabaseFilter = db.Database.GetDbConnection().Database
        };
        using IDisposable subscription = DiagnosticListener.AllListeners.Subscribe(metrics);
        TResult result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
        Assert.Equal(2, metrics.Transactions.Count);
        Assert.Equal(2, metrics.Sql["reserveBatch"].Count);
        Assert.False(metrics.Sql.ContainsKey("reserve"));
        return result;
    }

    private static async Task<IdempotencyRecord> AssertBoundaryReceiptAsync(CustomersDbContext db, string operation,
        string rejectedKey, string correctedKey, string fingerprint, int expectedCount, CancellationToken ct)
    {
        Assert.Equal(expectedCount, await db.Set<IdempotencyRecord>().CountAsync(ct));
        Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(row => row.CompletedAtUtc == null, ct));
        // Query the original spelling to prove SQL considers the two keys equivalent.
        IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking()
            .SingleAsync(row => row.OperationName == operation && row.IdempotencyKey == rejectedKey, ct);
        Assert.Equal((correctedKey, fingerprint, IdempotencyCompletion.NoResponseVersion),
            (receipt.IdempotencyKey, receipt.Fingerprint, receipt.ResultVersion));
        Assert.NotNull(receipt.CompletedAtUtc);
        Assert.Null(receipt.ResourceId);
        Assert.Null(receipt.Result);
        return receipt;
    }

    // Expected persisted fingerprint uses the approved v2 field sequence, independent of handler execution.
    private static string CustomerFingerprint(ImportCustomerItem item) => BusinessIdempotencyFingerprint.ComputeVersion2(
        item.Id, item.Action, item.Code, item.Name, item.FirstName, item.LastName, item.NationalCode,
        item.EconomicCode, item.RegistrationNumber, item.Phone, item.Address, item.PostalCode, item.CreditLimit,
        item.IsActive, item.IsDeleted, item.DeletedByUserId, item.DeleteReason, item.OutSourceID, item.OutSourceStatusID, item.OutSourceCompanyID);

    private static string StoreFingerprint(ImportStoreItem item) => BusinessIdempotencyFingerprint.ComputeVersion2(
        item.Id, item.Action, item.CustomerId, item.Name, item.Code, item.Phone, item.Fax, item.Address,
        item.PostalCode, item.Latitude, item.Longitude, item.CityId, item.TagCode, item.NfcTagGuid,
        item.VisitQrCode, item.Description, item.DiscountPercent, item.IsActive);

    private static async Task CaptureReservationPlanAsync(CustomersDbContext db, string sql, string operation, string planPath, CancellationToken ct)
    {
        string fingerprint = BusinessIdempotencyFingerprint.ComputeVersion2("plan");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO customers.IdempotencyRecords
                (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResultVersion, CompletedAtUtc)
            SELECT NEWID(), {operation}, 'plan', CONCAT('plan-', n), {fingerprint}, 2, SYSUTCDATETIME()
            FROM (SELECT TOP (10000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) n
                FROM sys.all_objects a CROSS JOIN sys.all_objects b) seed;
            """, ct);

        await using var connection = new SqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Captured parameterized production SQL, with synthetic inputs only.
        command.CommandText = $"SET STATISTICS XML ON; {sql} SET STATISTICS XML OFF;";
#pragma warning restore CA2100
        command.Parameters.Add("@json", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(Enumerable.Range(9751, 500)
            .Select((index, ordinal) => new
            {
                ordinal, id = Guid.NewGuid(), OperationName = operation, ScopeKey = "plan",
                Key = $"plan-{index}", Fingerprint = fingerprint
            }));

        var plans = new XElement("ActualReservationPlans");
        await using (SqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            do
            {
                while (await reader.ReadAsync(ct))
                {
                    if (reader.FieldCount == 1 && reader.GetValue(0) is string xml)
                    {
                        plans.Add(XDocument.Parse(xml).Root);
                    }
                }
            }
            while (await reader.NextResultAsync(ct));
        }
        await transaction.RollbackAsync(ct);
        XNamespace ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
        Assert.Contains(plans.Descendants(ns + "RelOp"), node =>
            (string?)node.Attribute("PhysicalOp") == "Index Seek" &&
            node.Descendants(ns + "Object").Any(index => ((string?)index.Attribute("Index"))?.Contains(
                "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey", StringComparison.Ordinal) == true));
        Assert.DoesNotContain(plans.Descendants(ns + "RelOp"), node =>
            ((string?)node.Attribute("PhysicalOp"))?.EndsWith("Scan", StringComparison.Ordinal) == true &&
            node.Elements().SelectMany(element => element.Elements(ns + "Object")).Any(
                index => (string?)index.Attribute("Table") == "[IdempotencyRecords]"));
        await File.WriteAllTextAsync(planPath, plans.ToString(), ct);
    }
}
