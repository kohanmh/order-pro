using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Routing;

namespace OrderPro.Modules.Ordering.IntegrationTests;

/// <summary>
/// Isolated SQL proof that checkout_cart idempotency replays the same OrderId
/// and rejects a conflicting payload on the same key — real IdempotencyRecords + Orders.
/// </summary>
public sealed class CheckoutDuplicatePreventionSqlTests
{
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CartId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid Payment = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid Delivery = Guid.Parse("30000000-0000-0000-0000-000000000002");
    private static readonly Guid OtherPayment = Guid.Parse("30000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task Same_key_double_submit_replays_one_order_and_rejects_fingerprint_conflict()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_CheckoutIdempotency_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };

        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(ct);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            var orderId = Guid.NewGuid();
            await using (var setup = new SqlConnection(testBuilder.ConnectionString))
            {
                await setup.OpenAsync(ct);
                await setup.ExecuteAsync("CREATE SCHEMA [ordering]");
                await setup.ExecuteAsync(
                    """
                    CREATE TABLE [ordering].[Orders] (
                        Id uniqueidentifier NOT NULL PRIMARY KEY
                    );
                    """);
                await setup.ExecuteAsync(
                    """
                    CREATE TABLE [ordering].[IdempotencyRecords] (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        OperationName nvarchar(100) NOT NULL,
                        ScopeKey nvarchar(160) NOT NULL,
                        IdempotencyKey nvarchar(160) NOT NULL,
                        Fingerprint varchar(64) NOT NULL,
                        ResourceId uniqueidentifier NULL,
                        Result nvarchar(2000) NULL,
                        ResultVersion int NOT NULL,
                        CreatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
                        CompletedAtUtc datetime2 NULL,
                        ExpiresAtUtc datetime2 NULL,
                        CONSTRAINT UQ_Ordering_Receipt UNIQUE(OperationName,ScopeKey,IdempotencyKey)
                    );
                    """);
                await setup.ExecuteAsync(
                    "INSERT INTO [ordering].[Orders] (Id) VALUES (@OrderId);",
                    new { OrderId = orderId });
            }

            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(testBuilder.ConnectionString)
                .Options;

            // Exercise the real owning transaction, including reuse of the same scoped context after rollback.
            await using (var context = new OrderingDbContext(options))
            {
                var owner = new OrderingUnitOfWork(context);
                IBusinessIdempotency<OrderingWriteModule> executor = OrderingPersistenceFixture.Idempotency(context);
                IdempotencyExecution<OrderingWriteModule, Result<Guid>> operation = OrderingIdempotency.Define("rollback_checkout", "rollback-key", Fingerprint(Payment));
                Error error = OrderingErrors.IdempotencyConflict;
                Result<Guid> failed = await owner.ExecuteSerializableAsync(async token =>
                {
                    Result<Guid> result = await executor.ExecuteAsync(operation, _ => Task.FromResult(Result.Success(orderId)), token);
                    Assert.True(result.IsSuccess);
                    await owner.SaveChangesAsync(token);
                    return Result.Failure<Guid>(error);
                }, error, error, ct);
                Assert.True(failed.IsFailure);
                int stages = 0;
                Result<Guid> retried = await owner.ExecuteSerializableAsync(token => executor.ExecuteAsync(operation, _ =>
                {
                    stages++;
                    return Task.FromResult(Result.Success(orderId));
                }, token), error, error, ct);
                Assert.True(retried.IsSuccess);
                Assert.Equal(1, stages);

                IdempotencyExecution<OrderingWriteModule, Result<Guid>> optional = OrderingIdempotency.Define("optional_cart", "empty-key", Fingerprint(Payment));
                Result<Guid> noResource = await owner.ExecuteSerializableAsync(token => executor.ExecuteResourceOrReleaseAsync(optional,
                    _ => Task.FromResult(Result.Success(Guid.Empty)), token), error, error, ct);
                Assert.True(noResource.IsSuccess);
                Assert.Equal(Guid.Empty, noResource.Value);
                Assert.False((await executor.InspectAsync(optional, ct)).HasResult);
            }

            await using (var context = new OrderingDbContext(options))
            {
                IBusinessIdempotency<OrderingWriteModule> operations = OrderingPersistenceFixture.Idempotency(context);
                Result<string> key = RoutingOperationGuard.ScopedKey(UserId, "checkout-integrity-key");
                Assert.True(key.IsSuccess);
                IdempotencyExecution<OrderingWriteModule, Result<Guid>> operation = OrderingIdempotency.Define("checkout_cart", key.Value, Fingerprint(Payment));
                await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(ct);
                Result<Guid> claimed = await operations.ExecuteAsync(operation, _ => Task.FromResult(Result.Success(orderId)), ct);
                Assert.True(claimed.IsSuccess);
                await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }

            await using (var context = new OrderingDbContext(options))
            {
                IBusinessIdempotency<OrderingWriteModule> operations = OrderingPersistenceFixture.Idempotency(context);
                Result<EvaluatedIdempotency> sameKey = await CartIdempotency.EvaluateSharedAsync(
                    operations, UserId, "checkout_cart", "checkout-integrity-key", Fingerprint(Payment), ct);
                Assert.True(sameKey.IsSuccess);
                Assert.True(sameKey.Value.ShouldReplay);
                Assert.Equal(orderId, sameKey.Value.ResourceId);

                Result<EvaluatedIdempotency> conflict = await CartIdempotency.EvaluateSharedAsync(
                    operations, UserId, "checkout_cart", "checkout-integrity-key", Fingerprint(OtherPayment), ct);
                Assert.True(conflict.IsFailure);
                Assert.Equal(OrderingErrors.IdempotencyConflict.Code, conflict.Error.Code);
                await using var verify = new SqlConnection(testBuilder.ConnectionString);
                await verify.OpenAsync(ct);
                int operationRows = await verify.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [ordering].[IdempotencyRecords] WHERE OperationName = N'checkout_cart'");
                int orderRows = await verify.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [ordering].[Orders]");
                Assert.Equal(1, operationRows);
                Assert.Equal(1, orderRows);
            }
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
            await master.ExecuteAsync($"DROP DATABASE [{databaseName}]");
        }
    }

    private static object Fingerprint(Guid paymentMethodId) => new
    {
        CartId,
        PaymentMethodId = paymentMethodId,
        DeliveryMethodId = Delivery,
        VendorId = (Guid?)null,
        VendorBranchId = (Guid?)null,
        Notes = ""
    };
}
