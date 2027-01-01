using OrderPro.BuildingBlocks.Infrastructure.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Orders;
using OrderPro.Modules.Ordering.Infrastructure.VendorOrders;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class DistributorTransferReceiptSqlTests
{
    [Fact]
    public async Task Distributor_event_replay_uses_shared_receipts_and_preserves_historical_event_identity()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Requires isolated SQL Server.");
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master", Pooling = false };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderPro_DistributorReceipt_{Guid.NewGuid():N}";
        var settings = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var master = new SqlConnection(admin.ConnectionString);
        await master.OpenAsync(ct);
        try
        {
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")).Options;
            await using (var context = new OrderingDbContext(options))
            {
                await context.Database.MigrateAsync(ct);
            }
            await using var sql = new SqlConnection(settings.ConnectionString);
            await sql.OpenAsync(ct);
            Guid historical = Guid.NewGuid(), vendorOrder = Guid.NewGuid();
            var fresh = new ApplyDistributorTransferStatusCommand(Guid.NewGuid(), Guid.NewGuid(), vendorOrder, Guid.NewGuid(),
                "Accepted", null, null, null, null, false);
            await sql.ExecuteAsync(new CommandDefinition(
                "INSERT INTO ordering.DistributorTransferInbox(EventId,ProcessedAtUtc) VALUES(@historical,SYSUTCDATETIME());",
                new { historical }, cancellationToken: ct));

            async Task<Result> Send(ApplyDistributorTransferStatusCommand command)
            {
                await using var context = new OrderingDbContext(options);
                CommandRepositoryContext<OrderingDbContext> repositories = OrderingPersistenceFixture.RepositoryContext(context);
                var handler = new ApplyDistributorTransferStatusCommandHandler(
                    new OrderCommandRepository(repositories), new VendorOrderCommandRepository(repositories),
                    new DistributorVendorOrderStatusRepository(repositories), new OrderingUnitOfWork(context),
                    new DateTimeProvider(), OrderingPersistenceFixture.Idempotency(context));
                return await handler.Handle(command, ct);
            }

            Assert.True((await Send(fresh with { EventId = historical })).IsSuccess);
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.DistributorVendorOrderStatuses WHERE VendorOrderId=@vendorOrder;", new { vendorOrder }));
            Result[] duplicates = await Task.WhenAll(Send(fresh), Send(fresh));
            Assert.All(duplicates, result => Assert.True(result.IsSuccess));
            Assert.True((await Send(fresh with { TransferState = "Rejected" })).IsSuccess);
            Assert.Equal("Accepted", await sql.ExecuteScalarAsync<string>("SELECT TransferState FROM ordering.DistributorVendorOrderStatuses WHERE VendorOrderId=@vendorOrder;", new { vendorOrder }));
            var next = Guid.NewGuid();
            Assert.True((await Send(fresh with { EventId = next, TransferState = "Reconciled" })).IsSuccess);
            Assert.Equal("Reconciled", await sql.ExecuteScalarAsync<string>("SELECT TransferState FROM ordering.DistributorVendorOrderStatuses WHERE VendorOrderId=@vendorOrder;", new { vendorOrder }));
            var retry = Guid.NewGuid();
            Assert.True((await Send(fresh with { EventId = retry, TransferState = new string('X', 61) })).IsFailure);
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM ordering.IdempotencyRecords WHERE OperationName=N'distributor_transfer_status' AND IdempotencyKey=@key;",
                new { key = retry.ToString("N") }));
            Assert.Equal("Reconciled", await sql.ExecuteScalarAsync<string>("SELECT TransferState FROM ordering.DistributorVendorOrderStatuses WHERE VendorOrderId=@vendorOrder;", new { vendorOrder }));
            Assert.True((await Send(fresh with { EventId = retry, TransferState = "Ready" })).IsSuccess);
            Assert.Equal("Ready", await sql.ExecuteScalarAsync<string>("SELECT TransferState FROM ordering.DistributorVendorOrderStatuses WHERE VendorOrderId=@vendorOrder;", new { vendorOrder }));
            Assert.Equal(4, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.IdempotencyRecords WHERE OperationName=N'distributor_transfer_status' AND CompletedAtUtc IS NOT NULL;"));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.DistributorTransferInbox;"));
        }
        finally
        {
            if (await master.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.databases WHERE name=@database", new { database }) != 0)
            {
                await master.ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
            }
        }
    }
}