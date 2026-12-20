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
/// and rejects a conflicting payload on the same key — real RoutingOperations + Orders.
/// </summary>
public sealed class CheckoutDuplicatePreventionSqlTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);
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
                    CREATE TABLE [ordering].[RoutingOperations] (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        Operation nvarchar(50) NOT NULL,
                        IdempotencyKey nvarchar(160) NOT NULL,
                        RequestFingerprint nchar(64) NOT NULL,
                        ResourceId uniqueidentifier NOT NULL,
                        CreatedAtUtc datetime2 NOT NULL
                    );
                    """);
                await setup.ExecuteAsync(
                    "INSERT INTO [ordering].[Orders] (Id) VALUES (@OrderId);",
                    new { OrderId = orderId });
            }

            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(testBuilder.ConnectionString)
                .Options;

            await using (var context = new OrderingDbContext(options))
            {
                var operations = new RoutingOperationRepository(context);
                Result claimed = CartIdempotency.Claim(
                    operations,
                    UserId,
                    "checkout_cart",
                    "checkout-integrity-key",
                    Fingerprint(Payment),
                    orderId,
                    Now);
                Assert.True(claimed.IsSuccess);
                await context.SaveChangesAsync(ct);
            }

            await using (var context = new OrderingDbContext(options))
            {
                var operations = new RoutingOperationRepository(context);

                Result<IdempotencyDecision> sameKey = await CartIdempotency.EvaluateScopedAsync(
                    operations,
                    UserId,
                    "checkout_cart",
                    "checkout-integrity-key",
                    Fingerprint(Payment),
                    ct);
                Assert.True(sameKey.IsSuccess);
                Result<Guid?> replay = CartIdempotency.ReplayOrProceed(sameKey.Value);
                Assert.True(replay.IsSuccess);
                Assert.Equal(orderId, replay.Value);

                Result<IdempotencyDecision> conflict = await CartIdempotency.EvaluateScopedAsync(
                    operations,
                    UserId,
                    "checkout_cart",
                    "checkout-integrity-key",
                    Fingerprint(OtherPayment),
                    ct);
                Assert.True(conflict.IsSuccess);
                Assert.NotNull(conflict.Value.Error);
                Assert.Equal(OrderingErrors.IdempotencyConflict.Code, conflict.Value.Error.Code);

                await using var verify = new SqlConnection(testBuilder.ConnectionString);
                await verify.OpenAsync(ct);
                int operationRows = await verify.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [ordering].[RoutingOperations] WHERE Operation = N'checkout_cart'");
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
