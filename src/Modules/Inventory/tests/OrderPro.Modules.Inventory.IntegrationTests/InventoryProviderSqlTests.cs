using System.Collections.Concurrent;
using System.Reflection;
using Dapper;
using MassTransit;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Finance.IntegrationEvents;
using OrderPro.Modules.Inventory.Application.Assistant.Queries;
using OrderPro.Modules.Inventory.Application.CycleCounts;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries;
using OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;
using OrderPro.Modules.Inventory.Application.Lots.Queries;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Application.Maintenance.Queries;
using OrderPro.Modules.Inventory.Application.Movements.Queries;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries;
using OrderPro.Modules.Inventory.Application.Reservations.Queries;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.CreateStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.ReceiveStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Queries;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries;
using OrderPro.Modules.Inventory.Bootstrapper;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitReservation;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class InventoryProviderSqlTests
{
    [Fact]
    public async Task Legacy_cutover_preserves_evidence_and_blocks_unreconciled_rows()
    {
        await using var fixture = DatabaseFixture.Create();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var db = new InventoryDbContext(fixture.Options);
        IMigrator migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261129053359_AddRetryAndDeadLetterFieldsToOutboxInbox", ct);
        await using var sql = new SqlConnection(fixture.Connection);
        Guid pending = Guid.NewGuid(), historical = Guid.NewGuid(), duplicate = Guid.NewGuid(), resource = Guid.NewGuid(), inbox = Guid.NewGuid();
        string fingerprint = new('A', 64);
        string content = System.Text.Json.JsonSerializer.Serialize(new InventoryReleaseRequestedIntegrationEvent(inbox, DateTime.UtcNow, Guid.NewGuid(), []));
        await sql.ExecuteAsync(new CommandDefinition("""
            INSERT INTO inventory.OutboxMessages(Id,Type,Content,OccurredOnUtc) VALUES(@pending,N'legacy',N'{}',SYSUTCDATETIME());
            INSERT INTO inventory.InventoryOperations(Id,Operation,IdempotencyKey,RequestFingerprint,ResourceId,CreatedAtUtc)
              VALUES(@historical,N'legacy',N'key',@fingerprint,@resource,SYSUTCDATETIME()),(@duplicate,N'legacy',N'key',@fingerprint,@resource,SYSUTCDATETIME());
            INSERT INTO inventory.InboxMessages(Id,Type,Content,OccurredOnUtc,ProcessedOnUtc)
              VALUES(@inbox,N'InventoryReleaseRequestedIntegrationEvent',@content,SYSUTCDATETIME(),SYSUTCDATETIME());
            """, new { pending, historical, duplicate, fingerprint, resource, inbox, content }, cancellationToken: ct));
        Assert.Equal(51221, (await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: ct))).Number);
        await sql.ExecuteAsync(new CommandDefinition("UPDATE inventory.OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@pending;", new { pending }, cancellationToken: ct));
        Assert.Equal(51223, (await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: ct))).Number);
        await sql.ExecuteAsync(new CommandDefinition("DELETE FROM inventory.InventoryOperations WHERE Id=@duplicate;", new { duplicate }, cancellationToken: ct));
        await migrator.MigrateAsync(cancellationToken: ct);
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE Id=@historical AND OperationName=N'legacy' AND ScopeKey=N'global' AND Fingerprint=@fingerprint AND ResourceId=@resource AND CompletedAtUtc IS NOT NULL;", new { historical, fingerprint, resource }, cancellationToken: ct)));
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM inventory_messaging_archive.InventoryOperations WHERE Id=@historical;", new { historical }, cancellationToken: ct)));
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM inventory.InboxMessages WHERE Id=@inbox AND Status=3 AND SourceModule=N'ordering' AND HandlerKey=N'inventory.release-requested';", new { inbox }, cancellationToken: ct)));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Inventory_commands_queries_and_ordering_saga_use_real_sql_and_rabbitmq()
    {
        string? rabbit = Environment.GetEnvironmentVariable("ORDERPRO_INVENTORY_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(rabbit), "Use a dedicated RabbitMQ fixture.");
        await using var fixture = DatabaseFixture.Create();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(110));
        CancellationToken ct = limit.Token;
        await using (var db = new InventoryDbContext(fixture.Options))
        {
            await db.Database.MigrateAsync(ct);
            Assert.False(db.Database.HasPendingModelChanges());
        }
        await fixture.CreatePrincipalsAsync(ct);
        Guid productId = Guid.NewGuid(), lotProductId = Guid.NewGuid(), branchId = Guid.NewGuid(), actor = Guid.NewGuid();
        Guid routeId = Guid.NewGuid(), shipmentId = Guid.NewGuid(), shipmentItemId = Guid.NewGuid(), returnedOrderId = Guid.NewGuid(), returnedOrderLine = Guid.NewGuid();
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:WriteDatabase"] = fixture.Write;
        builder.Configuration["ConnectionStrings:ReadDatabase"] = fixture.Read;
        builder.Configuration["Inventory:Messaging:Unified:Delivery:PollMilliseconds"] = "200";
        builder.Services.AddApplication([InventoryModule.ApplicationAssembly]);
        builder.Services.AddSingleton<IDateTimeProvider, Clock>();
        builder.Services.AddSingleton<Outcomes>();
        builder.Services.AddInventoryModule(builder.Configuration);
        var interruption = new ReceiptPostInterruption();
        builder.Services.AddDbContext<InventoryDbContext>(options => options.AddInterceptors(interruption));
        builder.Services.AddSingleton(Stub<ICatalogProductDirectoryApi>((method, args) => method.Name == nameof(ICatalogProductDirectoryApi.LookupProductsAsync)
            ? Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([.. ((IEnumerable<Guid>)args[0]!).Select(id => new CatalogProductLookupItem(id, "Product", "sku", 1, 100, 1, 25m))])
            : throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IOrderingFulfillmentLookupApi>((method, _) => method.Name switch
        {
            nameof(IOrderingFulfillmentLookupApi.GetShipmentItemAsync) => Task.FromResult(Result.Success(new OrderingShipmentItemLookup(shipmentItemId,
                shipmentId, returnedOrderId, returnedOrderLine, null, "Delivered", 2, 2, 0, null))),
            nameof(IOrderingFulfillmentLookupApi.GetRouteAsync) => Task.FromResult(Result.Success(new OrderingRouteLookup(routeId, "Delivered", [returnedOrderId]))),
            _ => throw new NotSupportedException(method.Name)
        }));
        builder.Services.AddMassTransit(registration =>
        {
            InventoryModule.ConfigureConsumers(builder.Configuration)(registration, "test");
            registration.AddSagaStateMachine<PlaceOrderSaga, PlaceOrderSagaState>().InMemoryRepository();
            registration.AddConsumer<InvoiceObserver>();
            registration.AddConsumer<CancellationObserver>();
            registration.UsingRabbitMq((context, bus) => { bus.Host(new Uri(rabbit)); bus.ConfigureEndpoints(context); });
        });
        using IHost host = builder.Build();
        await using var sql = new SqlConnection(fixture.Connection);
        await sql.OpenAsync(ct);
        async Task<T> Send<T>(IRequest<T> request, CancellationToken? requestToken = null)
        {
            await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, requestToken ?? ct);
        }
        async Task<int> Count(string statement, object? parameters = null) => await sql.ExecuteScalarAsync<int>(new CommandDefinition(statement, parameters, cancellationToken: ct));
        async Task<decimal> Quantity(string statement, object? parameters = null) => await sql.ExecuteScalarAsync<decimal>(new CommandDefinition(statement, parameters, cancellationToken: ct));
        async Task<string> Version(string table, Guid id) => Convert.ToBase64String((await sql.ExecuteScalarAsync<byte[]>(new CommandDefinition($"SELECT RowVersion FROM inventory.{table} WHERE Id=@id", new { id }, cancellationToken: ct)))!);
        async Task WaitAsync(Func<bool> ready)
        {
            using var waitTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            waitTimeout.CancelAfter(TimeSpan.FromSeconds(15));
            while (!ready())
            {
                await Task.Delay(100, waitTimeout.Token);
            }
        }
        static string LegacyHash(params object?[] values) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
        async Task SeedLegacyReceipt(string operation, string key, string legacy)
        {
            string current = await sql.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT Fingerprint FROM inventory.IdempotencyRecords WHERE OperationName=@operation AND IdempotencyKey=@key;",
                new { operation, key }, cancellationToken: ct));
            Assert.StartsWith("v2:", current, StringComparison.Ordinal);
            // Fixture-only reconstruction of a pre-upgrade receipt; no production rewrite or rehash.
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition(
                "UPDATE inventory.IdempotencyRecords SET Fingerprint=@legacy, Result=N'{\"historical\":true}' WHERE OperationName=@operation AND IdempotencyKey=@key;",
                new { operation, key, legacy }, cancellationToken: ct)));
        }
        async Task VerifyLegacyReceipt<T>(IRequest<T> request, string operation, string key, string legacy,
            Guid resource, Action<T> assertReplay) where T : Result
        {
            await SeedLegacyReceipt(operation, key, legacy);
            const string statement = """
                SELECT Id, Fingerprint, ResourceId, Result, ResultVersion, CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc
                FROM inventory.IdempotencyRecords WHERE OperationName=@operation AND ScopeKey=N'global' AND IdempotencyKey=@key;
                """;
            var parameters = new { operation, key };
            IdempotencyRecord before = await sql.QuerySingleAsync<IdempotencyRecord>(new CommandDefinition(statement, parameters, cancellationToken: ct));
            Assert.Equal(resource, before.ResourceId);
            Assert.Equal(1, before.ResultVersion);
            Assert.NotNull(before.CompletedAtUtc);
            T replay = await Send(request);
            Assert.True(replay.IsSuccess, replay.Error.Code);
            assertReplay(replay);
            IdempotencyRecord after = await sql.QuerySingleAsync<IdempotencyRecord>(new CommandDefinition(statement, parameters, cancellationToken: ct));
            Assert.Equal((before.Id, legacy, before.ResourceId, before.Result, before.ResultVersion, before.CreatedAtUtc,
                before.CompletedAtUtc, before.ExpiresAtUtc), (after.Id, after.Fingerprint, after.ResourceId, after.Result,
                after.ResultVersion, after.CreatedAtUtc, after.CompletedAtUtc, after.ExpiresAtUtc));
        }
        await host.StartAsync(ct);
        try
        {
            Guid warehouse = (await Send(new CreateWarehouseCommand("Warehouse", "PRIME", branchId))).Value;
            Guid destination = (await Send(new CreateWarehouseCommand("Destination", "DEST", Guid.NewGuid()))).Value;
            Guid disposable = (await Send(new CreateWarehouseCommand("Disposable", "DELETE", null))).Value;
            Assert.True((await Send(new UpdateWarehouseCommand(warehouse, "Updated warehouse", "PRIME", branchId))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.Warehouses WHERE Id=@warehouse AND Name=N'Updated warehouse';", new { warehouse }));
            Assert.True((await Send(new ArchiveWarehouseCommand(disposable))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.Warehouses WHERE Id=@disposable AND IsActive=0;", new { disposable }));
            StockAdminResponse stock = (await Send(new CreateStockCommand(productId, warehouse, 5m, 0m, "stock-opening", Guid.NewGuid()))).Value;
            Assert.True((await Send(new AdjustStockCommand(productId, warehouse, 1m, "stock-adjust", Guid.NewGuid(), stock.RowVersion))).IsSuccess);
            Assert.Equal(6m, await Quantity("SELECT OnHandQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            Guid emptyStock = (await Send(new CreateStockCommand(Guid.NewGuid(), warehouse, 0m, 0m, "empty-stock", Guid.NewGuid()))).Value.Id;
            Assert.True((await Send(new ArchiveStockCommand(emptyStock))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.Stocks WHERE Id=@emptyStock AND IsActive=0;", new { emptyStock }));
            DateTime now = DateTime.UtcNow;
            var createLot = new CreateLotCommand(actor, lotProductId, warehouse, "EMPTY-LOT", null, null, 0m, 1m, "supplier", "lot-create");
            Result<InventoryLotResponse>[] lotResults = await Task.WhenAll(Send(createLot), Send(createLot));
            Assert.All(lotResults, result => Assert.True(result.IsSuccess, result.Error.Code));
            Assert.Equal(lotResults[0].Value.Id, lotResults[1].Value.Id);
            Guid zeroLot = lotResults[0].Value.Id;
            Assert.True((await Send(createLot with { LotNumber = "CONFLICT" })).IsFailure);
            string legacyLot = LegacyHash(createLot.ProductId, createLot.WarehouseId, createLot.LotNumber.Trim().ToUpperInvariant(),
                createLot.ManufacturedAt, createLot.ExpiresAt, createLot.OpeningQuantity, createLot.UnitCost, createLot.SupplierReference);
            await SeedLegacyReceipt("create_lot", createLot.IdempotencyKey, legacyLot);
            Result<InventoryLotResponse>[] legacyLotReplays = await Task.WhenAll(Send(createLot), Send(createLot));
            Assert.All(legacyLotReplays, result => Assert.Equal(zeroLot, result.Value.Id));
            Assert.True((await Send(createLot with { LotNumber = "CONFLICT-LEGACY" })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE OperationName=N'create_lot' AND IdempotencyKey=N'lot-create' AND Fingerprint=@legacyLot;", new { legacyLot }));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE OperationName=N'create_lot' AND IdempotencyKey=N'lot-create' AND CompletedAtUtc IS NOT NULL;"));
            var changeQuality = new SetLotQualityCommand(actor, zeroLot, "Quarantine", "fixture", await Version("InventoryLots", zeroLot), "lot-quality");
            Assert.True((await Send(changeQuality)).IsFailure);
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE IdempotencyKey=N'lot-quality';"));
            var receiptCommand = new CreatePurchaseReceiptCommand(actor, "RECEIPT-1", warehouse, branchId, "supplier-ref", now,
                [new(lotProductId, 10m, "RECEIPT-LOT", null, null, 1m)], "receipt-create");
            PurchaseReceiptResponse receipt = (await Send(receiptCommand)).Value;
            Assert.True((await Send(receiptCommand)).Value.Replayed);
            string legacyReceipt = LegacyHash("v1", receiptCommand.ReceiptNumber, receiptCommand.WarehouseId, receiptCommand.VendorBranchId,
                receiptCommand.SupplierDocumentNumber, receiptCommand.ReceivedAtUtc, string.Join(';', receiptCommand.Lines.OrderBy(x => x.ProductId)
                    .ThenBy(x => x.LotNumber, StringComparer.Ordinal).Select(x => $"{x.ProductId:N}:{x.LotNumber}:{x.Quantity}:{x.ManufacturedAt}:{x.ExpiresAt}:{x.UnitCost}")));
            await SeedLegacyReceipt("create_receipt", receiptCommand.IdempotencyKey, legacyReceipt);
            Assert.Equal(receipt.Id, (await Send(receiptCommand)).Value.Id);
            Assert.True((await Send(receiptCommand)).Value.Replayed);
            Assert.True((await Send(receiptCommand with { ReceiptNumber = "CONFLICT-LEGACY" })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE OperationName=N'create_receipt' AND IdempotencyKey=N'receipt-create' AND Fingerprint=@legacyReceipt;", new { legacyReceipt }));
            var postReceipt = new PostPurchaseReceiptCommand(actor, receipt.Id, receipt.RowVersion, "receipt-post");
            interruption.Fail = true;
            try
            {
                Assert.True((await Send(postReceipt)).IsFailure);
                Assert.Equal(1, interruption.Attempts);
                await CheckPostRollback();
            }
            finally
            {
                interruption.Fail = false;
            }
            using (var canceled = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                interruption.Cancel = canceled;
                try
                {
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Send(postReceipt, canceled.Token));
                    Assert.Equal(2, interruption.Attempts);
                    await CheckPostRollback();
                }
                finally
                {
                    interruption.Cancel = null;
                }
            }
            Assert.True((await Send(postReceipt)).IsSuccess);
            await VerifyLegacyReceipt(postReceipt with { ActorUserId = Guid.NewGuid() }, "post_receipt", "receipt-post",
                LegacyHash(receipt.Id), receipt.Id, replay => Assert.True(replay.Value.Replayed));
            Assert.True((await Send(postReceipt with { ReceiptId = Guid.NewGuid() })).IsFailure);

            async Task CheckPostRollback()
            {
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE IdempotencyKey=N'receipt-post';"));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.InventoryLots WHERE LotNumber=N'RECEIPT-LOT';"));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.Stocks WHERE ProductId=@lotProductId;", new { lotProductId }));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.StockMovements WHERE CorrelationId=@id;", new { receipt.Id }));
                Assert.Equal(receipt.RowVersion, await Version("PurchaseReceipts", receipt.Id));
            }
            Result<InventoryLotResponse> quality = await Send(changeQuality);
            Assert.True(quality.IsSuccess, quality.Error.Code);
            string legacyQuality = LegacyHash(changeQuality.LotId, Enum.Parse<InventoryLotStatus>(changeQuality.Status, true).ToString(), changeQuality.Reason);
            await SeedLegacyReceipt("lot_quality", changeQuality.IdempotencyKey, legacyQuality);
            Assert.Equal(zeroLot, (await Send(changeQuality)).Value.Id);
            Assert.True((await Send(changeQuality with { Reason = "CONFLICT-LEGACY" })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE OperationName=N'lot_quality' AND IdempotencyKey=N'lot-quality' AND Fingerprint=@legacyQuality;", new { legacyQuality }));
            Guid lotId = await sql.ExecuteScalarAsync<Guid>(new CommandDefinition("SELECT Id FROM inventory.InventoryLots WHERE LotNumber=N'RECEIPT-LOT';", cancellationToken: ct));
            var createTransfer = new CreateStockTransferCommand(actor, "TRANSFER-1", warehouse, destination,
                [new(lotProductId, lotId, 2m)], "transfer-create");
            StockTransferResponse transfer = (await Send(createTransfer)).Value;
            var dispatch = new DispatchStockTransferCommand(transfer.Id, transfer.RowVersion, "transfer-dispatch");
            Assert.True((await Send(dispatch)).IsSuccess);
            var receive = new ReceiveStockTransferCommand(transfer.Id, await Version("StockTransfers", transfer.Id), "transfer-receive");
            Assert.True((await Send(receive)).IsSuccess);
            string transferVersion = await Version("StockTransfers", transfer.Id);
            await VerifyLegacyReceipt(createTransfer, "create_transfer", "transfer-create",
                LegacyHash("v1", createTransfer.TransferNumber, warehouse, destination, $"{lotProductId:N}:{lotId:N}:{createTransfer.Lines[0].Quantity}"),
                transfer.Id, replay => Assert.True(replay.Value.Replayed));
            await VerifyLegacyReceipt(dispatch, "dispatch_transfer", "transfer-dispatch",
                LegacyHash(transfer.Id), transfer.Id, replay => Assert.True(replay.Value.Replayed));
            await VerifyLegacyReceipt(receive, "receive_transfer", "transfer-receive",
                LegacyHash(transfer.Id), transfer.Id, replay => Assert.True(replay.Value.Replayed));
            Assert.True((await Send(createTransfer with { TransferNumber = "UNEXPECTED" })).IsFailure);
            Assert.True((await Send(dispatch with { TransferId = Guid.NewGuid() })).IsFailure);
            Assert.True((await Send(receive with { TransferId = Guid.NewGuid() })).IsFailure);
            Assert.Equal(transferVersion, await Version("StockTransfers", transfer.Id));
            Assert.Equal(2, await Count("SELECT COUNT(*) FROM inventory.StockMovements WHERE CorrelationId=@id;", new { transfer.Id }));

            var createCount = new CreateCycleCountCommand(actor, "COUNT-1", warehouse, now, [new(lotId, 7m, "fixture")], "count-create");
            CycleCountResponse count = (await Send(createCount)).Value;
            var postCount = new PostCycleCountCommand(count.Id, count.RowVersion, "count-post");
            Assert.True((await Send(postCount)).IsSuccess);
            await VerifyLegacyReceipt(createCount, "create_count", "count-create",
                LegacyHash("v1", createCount.CountNumber, warehouse, now, $"{lotId:N}:{createCount.Lines[0].CountedQuantity}:fixture"),
                count.Id, replay => Assert.True(replay.Value.Replayed));
            await VerifyLegacyReceipt(postCount, "post_count", "count-post",
                LegacyHash(count.Id), count.Id, replay => Assert.True(replay.Value.Replayed));
            Assert.True((await Send(createCount with { CountNumber = "UNEXPECTED" })).IsFailure);
            Assert.True((await Send(postCount with { CycleCountId = Guid.NewGuid() })).IsFailure);
            Assert.Equal(7m, await Quantity("SELECT Quantity FROM inventory.InventoryLots WHERE Id=@lotId;", new { lotId }));

            // The incoming distributor warehouse policy applies to the reservation scenario, not the preceding manual CRUD checks.
            await sql.ExecuteAsync(new CommandDefinition("UPDATE inventory.Warehouses SET IsDistributorManaged=1 WHERE Id=@warehouse;", new { warehouse }, cancellationToken: ct));
            IBus bus = host.Services.GetRequiredService<IBus>();
            Outcomes outcomes = host.Services.GetRequiredService<Outcomes>();
            OrderSubmittedIntegrationEvent order = Order(productId, branchId, 3);
            await bus.Publish(order, ct);
            await WaitAsync(() => outcomes.Invoices.ContainsKey(order.OrderId));
            Assert.Equal(3m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            await bus.Publish(new InvoiceIssuanceFailedIntegrationEvent(Guid.NewGuid(), now, order.OrderId, "fixture invoice failure"), ct);
            await WaitAsync(() => outcomes.Cancellations.ContainsKey(order.OrderId));
            Assert.Equal(0m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            Assert.Contains("released", outcomes.Cancellations[order.OrderId], StringComparison.OrdinalIgnoreCase);
            OrderSubmittedIntegrationEvent rejected = Order(productId, branchId, 99);
            await bus.Publish(rejected, ct);
            await WaitAsync(() => outcomes.Cancellations.ContainsKey(rejected.OrderId));
            Assert.False(outcomes.Invoices.ContainsKey(rejected.OrderId));
            Assert.Equal(0m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.StockReservations WHERE OrderItemId=@id;", new { id = order.Lines[0].OrderLineId }));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            while (await Count("SELECT COUNT(*) FROM inventory.OutboxMessages WHERE EventKind=1 AND Status=2;") < 3)
            {
                await Task.Delay(100, timeout.Token);
            }
            Assert.Equal(3, await Count("SELECT COUNT(*) FROM inventory.OutboxMessages WHERE EventKind=1 AND Status=2;"));
            Assert.Equal(3, await Count("SELECT COUNT(*) FROM inventory.InboxMessages WHERE Status=3;"));
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.OutboxMessages WHERE Status IN (0,1,3,5,6);"));
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.InboxMessages WHERE Status<>3;"));
            Guid reservation = await sql.ExecuteScalarAsync<Guid>(new CommandDefinition("SELECT Id FROM inventory.StockReservations WHERE OrderItemId=@id;", new { id = order.Lines[0].OrderLineId }, cancellationToken: ct));
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                await VerifyQueriesAsync(scope.ServiceProvider, warehouse, branchId, productId, stock.Id, lotId, receipt.Id, transfer.Id, count.Id, reservation, ct);
            }
            await sql.ExecuteAsync(new CommandDefinition("UPDATE inventory.Warehouses SET IsDistributorManaged=0 WHERE Id=@warehouse;", new { warehouse }, cancellationToken: ct));
            // Legacy allocated reservations are an established input to route returns. Seed that state through the real repository/UoW,
            // then execute the existing commit and return commands (the current order-reservation flow is warehouse-level).
            Guid allocatedReservationId;
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                IStockCommandRepository stocks = scope.ServiceProvider.GetRequiredService<IStockCommandRepository>();
                IInventoryLotCommandRepository lots = scope.ServiceProvider.GetRequiredService<IInventoryLotCommandRepository>();
                Stock allocatedStock = (await stocks.GetByProductWarehouseAsync(lotProductId, warehouse, ct))!;
                InventoryLot allocatedLot = (await lots.GetByIdAsync(lotId, ct))!;
                Assert.True(allocatedStock.Reserve(2m, now).IsSuccess);
                Assert.True(allocatedLot.Reserve(2m, DateOnly.FromDateTime(now), now).IsSuccess);
                StockReservation allocatedReservation = StockReservation.Create(allocatedStock, returnedOrderLine, 2m, "legacy-allocation", now.AddDays(1), now).Value;
                allocatedReservationId = allocatedReservation.Id;
                scope.ServiceProvider.GetRequiredService<IStockReservationCommandRepository>().Add(allocatedReservation);
                scope.ServiceProvider.GetRequiredService<IStockReservationLotAllocationCommandRepository>().Add(
                    StockReservationLotAllocation.Create(allocatedReservationId, lotId, 2m).Value);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
            Assert.True((await Send(new CommitReservationCommand(allocatedReservationId, "legacy-commit", returnedOrderId))).IsSuccess);
            var returnCommand = new ApplyRouteReturnCommand(actor, routeId, shipmentItemId, allocatedReservationId, "RECEIPT-LOT", 1m, 0m, "legacy-return");
            Result<RouteReturnReceiptResponse> returned = await Send(returnCommand);
            Assert.True(returned.IsSuccess, returned.Error.Code);
            Assert.True((await Send(returnCommand)).Value.Replayed);
            string currentReturn = await sql.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT RequestFingerprint FROM inventory.RouteReturnReceipts WHERE IdempotencyKey=N'legacy-return';", cancellationToken: ct));
            Assert.StartsWith("v2:", currentReturn, StringComparison.Ordinal);
            string legacyReturn = LegacyHash(returnCommand.RouteId, returnCommand.ShipmentItemId, returnCommand.ReservationId,
                returnCommand.LotNumberSnapshot.Trim(), returnCommand.SellableQuantity, returnCommand.DamagedQuantity);
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition(
                "UPDATE inventory.RouteReturnReceipts SET RequestFingerprint=@legacyReturn WHERE IdempotencyKey=N'legacy-return';", new { legacyReturn }, cancellationToken: ct)));
            Assert.True((await Send(returnCommand)).Value.Replayed);
            Assert.True((await Send(returnCommand with { SellableQuantity = 2m })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.RouteReturnReceipts WHERE IdempotencyKey=N'legacy-return' AND RequestFingerprint=@legacyReturn;", new { legacyReturn }));
            Result<RouteReturnReceiptResponse> damaged = await Send(returnCommand with { SellableQuantity = 0m, DamagedQuantity = 1m, IdempotencyKey = "legacy-damaged" });
            Assert.True(damaged.IsSuccess, damaged.Error.Code);
            Assert.Equal(2, await Count("SELECT COUNT(*) FROM inventory.RouteReturnReceipts WHERE ReservationId=@allocatedReservationId;", new { allocatedReservationId }));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.StockReservationLotAllocations WHERE ReservationId=@allocatedReservationId AND Status=N'committed';", new { allocatedReservationId }));
            Assert.Equal(1m, await Quantity("SELECT Quantity FROM inventory.InventoryLots WHERE LotNumber=N'RECEIPT-LOT-DMG';"));
            Guid damagedLot = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM inventory.InventoryLots WHERE LotNumber=N'RECEIPT-LOT-DMG';", cancellationToken: ct));
            var release = new ReleaseReturnLotCommand(actor, damagedLot, "inspection-fixture", "sellable",
                await Version("InventoryLots", damagedLot), "release-fixture");
            Assert.True((await Send(release)).IsSuccess);
            string releaseVersion = await Version("InventoryLots", damagedLot);
            await VerifyLegacyReceipt(release with { ActorUserId = Guid.NewGuid(), IdempotencyKey = " RELEASE-FIXTURE " },
                "release_return_lot", "release-fixture", LegacyHash("v1", damagedLot, release.InspectionReference, release.InspectionOutcome),
                damagedLot, _ => { });
            Assert.True((await Send(release with { InspectionReference = "changed" })).IsFailure);
            Assert.True((await Send(release with { IdempotencyKey = "release-already-done" })).IsSuccess);
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM inventory.IdempotencyRecords WHERE IdempotencyKey=N'release-already-done';"));
            Assert.Equal(releaseVersion, await Version("InventoryLots", damagedLot));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM inventory.StockMovements WHERE IdempotencyKey=@key;",
                new { key = $"return-lot:{damagedLot:N}:quality-release" }));
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                IMovementsQueryRepository history = scope.ServiceProvider.GetRequiredService<IMovementsQueryRepository>();
                Assert.Equal(1, await history.GetInventoryOperationsCountAsync("release-fixture", ct));
                InventoryOperationItemResponse released = Assert.Single(await history.GetInventoryOperationsRowsAsync("release-fixture", 0, 1, ct));
                Assert.Equal(("release_return_lot", damagedLot), (released.Operation, released.ResourceId));
                Assert.Contains(await history.GetStockMovementsRowsAsync(null, lotProductId, warehouse, "release", null, null,
                    null, 0, 0, [Guid.Empty], 0, 100, ct), row => row.CorrelationId == damagedLot);
            }

            // The final reservation contention scenario also uses a distributor-managed warehouse.
            await sql.ExecuteAsync(new CommandDefinition("UPDATE inventory.Warehouses SET IsDistributorManaged=1 WHERE Id=@warehouse;", new { warehouse }, cancellationToken: ct));
            var firstLine = Guid.NewGuid();
            var secondLine = Guid.NewGuid();
            var firstOrder = new ReserveOrderStockCommand(Guid.NewGuid(), [new(productId, 4, firstLine, branchId)]);
            var secondOrder = new ReserveOrderStockCommand(Guid.NewGuid(), [new(productId, 4, secondLine, branchId)]);
            bool[] deadlockVictims = await Task.WhenAll(ReserveWithContention(firstOrder), ReserveWithContention(secondOrder));
            Assert.InRange(deadlockVictims.Count(victim => victim), 0, 1);
            Guid reservedLine = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT OrderItemId FROM inventory.StockReservations WHERE OrderItemId IN (@firstLine, @secondLine);",
                new { firstLine, secondLine }, cancellationToken: ct));
            Assert.Equal(4m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            ReserveOrderStockCommand winner = reservedLine == firstLine ? firstOrder : secondOrder;
            Assert.True((await Send(new ReleaseOrderStockCommand(winner.OrderId, [reservedLine]))).IsSuccess);
            Assert.Equal(0m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));
            Assert.True((await Send(reservedLine == firstLine ? secondOrder : firstOrder)).IsSuccess);
            Assert.Equal(4m, await Quantity("SELECT ReservedQuantity FROM inventory.Stocks WHERE Id=@id;", new { stock.Id }));

            async Task<bool> ReserveWithContention(ReserveOrderStockCommand command)
            {
                try
                {
                    Result outcome = await Send(command);
                    Assert.True(outcome.IsSuccess || outcome.Error == InventoryErrors.ConcurrencyConflict, outcome.Error.Code);
                    return false;
                }
                catch (InvalidOperationException exception)
                    when (exception.InnerException is DbUpdateException { InnerException: SqlException { Number: 1205 } })
                {
                    // A serializable stock reservation can lose a lock race. Check durable state and retry after release.
                    return true;
                }
            }
            await using var reader = new SqlConnection(fixture.Read);
            Assert.Equal(1, await reader.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM inventory.Warehouses WHERE Id=@warehouse;", new { warehouse }, cancellationToken: ct)));
            foreach (string mutation in new[] { "INSERT INTO inventory.Warehouses(Id,Name,Code,IsActive) VALUES(NEWID(),N'denied',N'denied',1);", "UPDATE inventory.Warehouses SET Name=N'denied' WHERE Id=@warehouse;", "DELETE FROM inventory.Warehouses WHERE Id=@warehouse;" })
            {
                Assert.Equal(229, (await Assert.ThrowsAsync<SqlException>(() => reader.ExecuteAsync(new CommandDefinition(mutation, new { warehouse }, cancellationToken: ct)))).Number);
            }
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await host.StopAsync(stop.Token);
        }
    }

    private sealed class ReceiptPostInterruption : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public CancellationTokenSource? Cancel { get; set; }
        public int Attempts { get; private set; }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (result == 0 || (Cancel is null && !Fail)
                || !eventData.Context!.ChangeTracker.Entries<IdempotencyRecord>().Any(entry => entry.Entity.IdempotencyKey == "receipt-post"))
            {
                return result;
            }
            Attempts++;
            if (Cancel is { } cancellation)
            {
                await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }
            throw new DbUpdateException("Injected failure after posting the receipt and movement rows.");
        }
    }

    private static OrderSubmittedIntegrationEvent Order(Guid productId, Guid branchId, int quantity) =>
        new(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            "customer", "store", "vendor", "", "", "", "", "", 100, 0, 0, 100, "IRR", null,
            [new(Guid.NewGuid(), productId, branchId, quantity, 100, 60, "", "", "product", "sku", "unit", "vendor", 0, 0, 0)]);

    private static async Task VerifyQueriesAsync(IServiceProvider s, Guid warehouse, Guid branch, Guid product, Guid stock, Guid lot, Guid receipt, Guid transfer, Guid count, Guid reservation, CancellationToken ct)
    {
        IAssistantQueryRepository assistant = s.GetRequiredService<IAssistantQueryRepository>();
        Assert.NotNull(await assistant.GetAssistantIncomingAsync(product, ct));
        Assert.Equal(product, (await assistant.GetAssistantProductAvailabilityAsync(product, ct)).ProductId);
        ICycleCountsQueryRepository counts = s.GetRequiredService<ICycleCountsQueryRepository>();
        Assert.NotNull(await counts.GetCycleCountHeaderAsync(count, ct));
        Assert.Single(await counts.GetCycleCountLinesAsync(count, ct));
        Assert.Equal(1, await counts.GetCycleCountsCountAsync(null, warehouse, null, ct));
        Assert.Single(await counts.GetCycleCountsRowsAsync(null, warehouse, null, 0, 100, ct));
        Assert.NotEmpty(await s.GetRequiredService<IIntelligenceQueryRepository>().GetIntelligenceStocksAsync(warehouse, product, 0, 0, null, [Guid.Empty], ct));
        ILotsQueryRepository lots = s.GetRequiredService<ILotsQueryRepository>();
        Assert.NotNull(await lots.GetLotAsync(lot, ct));
        Assert.True(await lots.GetLotsCountAsync(warehouse, null, null, null, null, null, 0, [Guid.Empty], ct) > 0);
        Assert.NotEmpty(await lots.GetLotsRowsAsync(warehouse, null, null, null, null, null, 0, [Guid.Empty], 0, 100, ct));
        Assert.NotNull(await s.GetRequiredService<IMaintenanceQueryRepository>().GetInventoryDiscrepanciesAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct));
        IMovementsQueryRepository movements = s.GetRequiredService<IMovementsQueryRepository>();
        Assert.True(await movements.GetInventoryOperationsCountAsync(null, ct) >= 8);
        Assert.NotEmpty(await movements.GetInventoryOperationsRowsAsync(null, 0, 100, ct));
        Assert.True(await movements.GetStockMovementsCountAsync(stock, product, warehouse, null, null, null, null, 0, 0, [Guid.Empty], ct) > 0);
        Assert.NotEmpty(await movements.GetStockMovementsRowsAsync(stock, product, warehouse, null, null, null, null, 0, 0, [Guid.Empty], 0, 100, ct));
        IPurchaseReceiptsQueryRepository receipts = s.GetRequiredService<IPurchaseReceiptsQueryRepository>();
        Assert.NotNull(await receipts.GetPurchaseReceiptHeaderAsync(receipt, ct));
        Assert.Single(await receipts.GetPurchaseReceiptLinesAsync(receipt, ct));
        Assert.Equal(1, await receipts.GetPurchaseReceiptsCountAsync(null, warehouse, null, 0, [Guid.Empty], ct));
        Assert.Single(await receipts.GetPurchaseReceiptsRowsAsync(null, warehouse, null, 0, [Guid.Empty], 0, 100, ct));
        IReservationsQueryRepository reservations = s.GetRequiredService<IReservationsQueryRepository>();
        Assert.NotNull(await reservations.GetReservationAsync(reservation, ct));
        Assert.Equal(1, await reservations.GetReservationsCountAsync(null, null, 0, 0, [Guid.Empty], ct));
        Assert.Single(await reservations.GetReservationsRowsAsync(null, null, 0, 0, [Guid.Empty], 0, 100, ct));
        IStocksQueryRepository stocks = s.GetRequiredService<IStocksQueryRepository>();
        Assert.NotNull(await stocks.GetAvailableStockAsync(product, warehouse, ct));
        Assert.NotNull(await stocks.GetBulkAvailableStockAsync(product, warehouse, ct));
        Assert.NotNull(await stocks.GetStockAsync(stock, ct));
        Assert.Equal(1, await stocks.GetStocksCountAsync(warehouse, product, 0, 0, 0, [Guid.Empty], [Guid.Empty], ct));
        Assert.Single(await stocks.GetStocksRowsAsync(warehouse, product, 0, 0, 0, [Guid.Empty], [Guid.Empty], 0, 100, ct));
        Assert.NotEmpty(await stocks.GetStocksWarehouseMatchesAsync(ct));
        Assert.Equal(6m, await stocks.GetStoreProductAvailabilityAsync(product, [warehouse], ct));
        Assert.Contains(warehouse, await stocks.LoadWarehouseIdsAsync([branch], ct));
        Assert.Single(await stocks.GetStoreProductsAvailabilityAsync([warehouse], [product], ct));
        Assert.True(await stocks.SearchWarehouseProductsWarehouseExistsAsync(warehouse, ct));
        Assert.NotEmpty(await stocks.SearchWarehouseProductsRowsAsync(warehouse, 0, [Guid.Empty], null, 100, ct));
        ITransfersQueryRepository transfers = s.GetRequiredService<ITransfersQueryRepository>();
        Assert.NotNull(await transfers.GetStockTransferHeaderAsync(transfer, ct));
        Assert.Single(await transfers.GetStockTransferLinesAsync(transfer, ct));
        Assert.Equal(1, await transfers.GetStockTransfersCountAsync(null, warehouse, null, ct));
        Assert.Single(await transfers.GetStockTransfersRowsAsync(null, warehouse, null, 0, 100, ct));
        IWarehousesQueryRepository warehouses = s.GetRequiredService<IWarehousesQueryRepository>();
        Assert.NotNull(await warehouses.GetWarehouseAsync(warehouse, ct));
        Assert.True(await warehouses.GetWarehousesCountAsync(null, 0, [Guid.Empty], ct) >= 2);
        Assert.NotEmpty(await warehouses.GetWarehousesRowsAsync(null, 0, [Guid.Empty], 0, 100, ct));
        Assert.NotEmpty(await warehouses.SearchWarehousesAsync(null, null, null, 100, ct));
    }

    private static T Stub<T>(Func<MethodInfo, object?[], object?> handler) where T : class
    {
        T proxy = DispatchProxy.Create<T, PublicApiStub>();
        ((PublicApiStub)(object)proxy).Handler = handler;
        return proxy;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type.")]
    internal class PublicApiStub : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args ?? []);
    }

    internal sealed class Outcomes
    {
        public ConcurrentDictionary<Guid, bool> Invoices { get; } = new();
        public ConcurrentDictionary<Guid, string> Cancellations { get; } = new();
    }
    internal sealed class InvoiceObserver(Outcomes outcomes) : IConsumer<InvoiceIssuanceRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<InvoiceIssuanceRequestedIntegrationEvent> context)
        {
            outcomes.Invoices[context.Message.OrderId] = true;
            return Task.CompletedTask;
        }
    }
    internal sealed class CancellationObserver(Outcomes outcomes) : IConsumer<OrderCancellationRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<OrderCancellationRequestedIntegrationEvent> context)
        {
            outcomes.Cancellations[context.Message.OrderId] = context.Message.Reason;
            return Task.CompletedTask;
        }
    }
    private sealed class Clock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    private sealed class DatabaseFixture : IAsyncDisposable
    {
        private readonly SqlConnectionStringBuilder admin;
        private readonly string name = $"OrderProInventoryAcceptance_{Guid.NewGuid():N}";
        private readonly string reader = $"inventory_read_{Guid.NewGuid():N}";
        private readonly string writer = $"inventory_write_{Guid.NewGuid():N}";
        private readonly string password = $"Fixture!{Guid.NewGuid():N}Z9";
        private DatabaseFixture(SqlConnectionStringBuilder admin) => this.admin = admin;
        public string Connection => new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = name }.ConnectionString;
        public string Read => new SqlConnectionStringBuilder(Connection) { UserID = reader, Password = password }.ConnectionString;
        public string Write => new SqlConnectionStringBuilder(Connection) { UserID = writer, Password = password }.ConnectionString;
        public DbContextOptions<InventoryDbContext> Options => new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer(Connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "inventory")).Options;
        public static DatabaseFixture Create()
        {
            string? configured = Environment.GetEnvironmentVariable("ORDERPRO_INVENTORY_TEST_SQLSERVER");
            Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Use a disposable local SQL Server instance.");
            var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
            Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
            return new DatabaseFixture(admin);
        }
        public async Task CreatePrincipalsAsync(CancellationToken ct)
        {
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{reader}] WITH PASSWORD=N'{password}'; CREATE LOGIN [{writer}] WITH PASSWORD=N'{password}';", cancellationToken: ct));
            await using var db = new SqlConnection(Connection);
            await db.ExecuteAsync(new CommandDefinition($"CREATE USER [{reader}] FOR LOGIN [{reader}]; CREATE USER [{writer}] FOR LOGIN [{writer}]; GRANT SELECT ON SCHEMA::inventory TO [{reader}]; DENY INSERT, UPDATE, DELETE ON SCHEMA::inventory TO [{reader}]; GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::inventory TO [{writer}];", cancellationToken: ct));
        }
        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync(new CommandDefinition($"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END; IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}]; IF SUSER_ID(N'{writer}') IS NOT NULL DROP LOGIN [{writer}];", cancellationToken: CancellationToken.None));
        }
    }
}
