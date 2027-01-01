using OrderPro.Modules.Catalog.Bootstrapper;
using Dapper;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.Domain.VendorProductReadModels;
using OrderPro.Modules.Pricing.IntegrationEvents;
using Newtonsoft.Json;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class CatalogMessagingSqlTests
{
    [Fact]
    public async Task Legacy_inbox_cutover_preserves_receipts_and_unified_worker_retries_atomically()
    {
        string? sqlServer = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_MESSAGING_TEST_SQL");
        if (sqlServer is null && Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_LOCALDB") != "1")
        {
            Assert.Skip("Configure isolated SQL Server or enable the disposable LocalDB Catalog messaging test.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        CancellationToken token = timeout.Token;
        string connectionString = new SqlConnectionStringBuilder(sqlServer ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true")
        {
            InitialCatalog = $"OrderProCatalogMessaging_{Guid.NewGuid():N}",
            TrustServerCertificate = true
        }.ConnectionString;
        VendorProductCreatedIntegrationEvent pending = CreateEvent();
        VendorProductCreatedIntegrationEvent processed = CreateEvent();
        VendorProductCreatedIntegrationEvent fresh = CreateEvent();

        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:WriteDatabase"] = connectionString;
        builder.Configuration["ConnectionStrings:ReadDatabase"] = CatalogQueryTestServices.ReadPlaceholder(connectionString);
        builder.Configuration["Catalog:Messaging:Unified:Delivery:PollMilliseconds"] = "1000";
        builder.Services.AddSingleton<IDateTimeProvider, TestClock>();
        builder.Services.AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application")]);
        builder.Services.AddCatalogModule(builder.Configuration);
        var failure = new FailFirstProjectionSave(fresh.VendorProductId);
        builder.Services.ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(failure));
        var confirmation = new TaskCompletionSource<ModuleMessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        string? rabbit = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_MESSAGING_TEST_RABBITMQ");
        builder.Services.AddMassTransit(registration =>
        {
            CatalogModule.ConfigureConsumers(builder.Configuration)(registration, "test");
            if (rabbit is null)
            {
                registration.UsingInMemory((context, bus) =>
                {
                    ConfigureConfirmationEndpoint(bus);
                    bus.ConfigureEndpoints(context);
                });
            }
            else
            {
                registration.UsingRabbitMq((context, bus) =>
                {
                    bus.Host(new Uri(rabbit));
                    ConfigureConfirmationEndpoint(bus);
                    bus.ConfigureEndpoints(context);
                });
            }
        });

        void ConfigureConfirmationEndpoint(IBusFactoryConfigurator bus) =>
            bus.ReceiveEndpoint("orderpro-module-pricing", endpoint =>
                endpoint.Handler<ModuleMessageEnvelope>(delivery =>
                {
                    confirmation.TrySetResult(delivery.Message);
                    return Task.CompletedTask;
                }));

        using IHost host = builder.Build();
        await using AsyncServiceScope setup = host.Services.CreateAsyncScope();
        CatalogDbContext database = setup.ServiceProvider.GetRequiredService<CatalogDbContext>();
        bool started = false;
        try
        {
            IMigrator migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync("20261205085156_AddProductStockAlerts", token);
            await using var sql = new SqlConnection(connectionString);
            await sql.OpenAsync(token);
            await InsertLegacyAsync(sql, pending, processed: false, token);
            await InsertLegacyAsync(sql, processed, processed: true, token);
            await migrator.MigrateAsync(cancellationToken: token);

            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM catalog_messaging_archive.InboxMessageConsumers WHERE InboxMessageId=@Id;
                """, new { processed.Id }, cancellationToken: token)));

            await host.StartAsync(token);
            started = true;
            IBus bus = host.Services.GetRequiredService<IBus>();
            await bus.Publish(processed, context => context.MessageId = Guid.NewGuid(), token);
            await bus.Publish(fresh, context => context.MessageId = Guid.NewGuid(), token);
            await bus.Publish(fresh, context => context.MessageId = Guid.NewGuid(), token);

            await WaitForStatusAsync(sql, fresh.Id, 2, token);
            Assert.Equal(0, await CountProjectionAsync(sql, fresh.VendorProductId, token));
            await WaitForStatusAsync(sql, fresh.Id, 3, token);
            await WaitForStatusAsync(sql, pending.Id, 3, token);
            Assert.Equal(1, await CountProjectionAsync(sql, fresh.VendorProductId, token));
            Assert.Equal(1, await CountProjectionAsync(sql, pending.VendorProductId, token));
            Assert.Equal(0, await CountProjectionAsync(sql, processed.VendorProductId, token));

            VendorProductCreatedIntegrationEvent routed = CreateEvent();
            var deliveryId = Guid.NewGuid();
            var envelope = new ModuleMessageEnvelope(deliveryId, routed.Id, "pricing", "catalog",
                MessageUrn.ForTypeString<VendorProductCreatedIntegrationEvent>(), 1,
                System.Text.Json.JsonSerializer.Serialize(routed), ConfirmationMode.InboxPersisted, null, null);
            ISendEndpoint endpoint = await bus.GetSendEndpoint(new Uri("queue:orderpro-module-catalog"));
            await endpoint.Send(envelope, context => context.MessageId = deliveryId, token);
            ModuleMessageEnvelope receipt = await confirmation.Task.WaitAsync(token);
            Assert.Equal("orderpro:inbox-persisted:v1", receipt.Contract);
            Assert.Equal(routed.Id, receipt.EventId);
            await WaitForStatusAsync(sql, routed.Id, 3, token);
            Assert.Equal(1, await CountProjectionAsync(sql, routed.VendorProductId, token));
            // Every registered Pricing contract is transported by the broker and observed in the real Catalog projection.
            var updated = new VendorProductUpdatedIntegrationEvent(Guid.NewGuid(), DateTime.UnixEpoch.AddSeconds(1),
                routed.VendorProductId, routed.VendorId, routed.VendorBranchId, routed.ProductId, "updated-sku", 2, true,
                2, DateTime.UnixEpoch.AddSeconds(1));
            await bus.Publish(updated, context => context.MessageId = Guid.NewGuid(), token);
            await WaitForStatusAsync(sql, updated.Id, 3, token);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM catalog.VendorProductReadModels
                WHERE VendorProductId=@Id AND VendorSku=N'updated-sku' AND MinimumQuantity=2 AND IsActive=1 AND SourceVersion=2;
                """, new { Id = routed.VendorProductId }, cancellationToken: token)));

            var archived = new VendorProductArchivedIntegrationEvent(Guid.NewGuid(), DateTime.UnixEpoch.AddSeconds(2),
                routed.VendorProductId, routed.VendorId, routed.VendorBranchId, routed.ProductId, "updated-sku", 2, false,
                3, DateTime.UnixEpoch.AddSeconds(2));
            await bus.Publish(archived, context => context.MessageId = Guid.NewGuid(), token);
            await WaitForStatusAsync(sql, archived.Id, 3, token);
            var stale = new VendorProductUpdatedIntegrationEvent(Guid.NewGuid(), DateTime.UnixEpoch.AddSeconds(1),
                routed.VendorProductId, routed.VendorId, routed.VendorBranchId, routed.ProductId, "stale-sku", 1, true,
                2, DateTime.UnixEpoch.AddSeconds(1));
            await bus.Publish(stale, context => context.MessageId = Guid.NewGuid(), token);
            await WaitForStatusAsync(sql, stale.Id, 3, token);
            await bus.Publish(archived, context => context.MessageId = Guid.NewGuid(), token);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM catalog.VendorProductReadModels
                WHERE VendorProductId=@Id AND VendorSku=N'updated-sku' AND MinimumQuantity=2 AND IsActive=0 AND SourceVersion=3;
                """, new { Id = routed.VendorProductId }, cancellationToken: token)));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM catalog.InboxMessages inbox
                JOIN catalog.OutboxMessages outbox ON outbox.CausationId=inbox.MessageId
                WHERE inbox.MessageId=@deliveryId AND outbox.EventKind=2;
                """, new { deliveryId }, cancellationToken: token)));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM catalog.InboxMessages WHERE EventId=@Id AND AttemptCount=2 AND Status=3;
                """, new { fresh.Id }, cancellationToken: token)));
        }
        finally
        {
            try
            {
                if (started)
                {
                    using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await host.StopAsync(shutdown.Token);
                }
            }
            finally
            {
                await database.Database.EnsureDeletedAsync(CancellationToken.None);
            }
        }

        Assert.False(await database.Database.CanConnectAsync(token));
    }

    private static VendorProductCreatedIntegrationEvent CreateEvent() =>
        new(Guid.NewGuid(), DateTime.UnixEpoch, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "sku", 1, true, 1, DateTime.UnixEpoch);

    private static async Task InsertLegacyAsync(
        SqlConnection sql, VendorProductCreatedIntegrationEvent message, bool processed, CancellationToken token)
    {
        await sql.ExecuteAsync(new CommandDefinition("""
            INSERT INTO catalog.InboxMessages(Id, Type, Content, OccurredOnUtc, ProcessedOnUtc)
            VALUES(@Id, @Type, @Content, @OccurredOnUtc, CASE WHEN @processed=1 THEN SYSUTCDATETIME() END);
            IF @processed=1
                INSERT INTO catalog.InboxMessageConsumers(InboxMessageId, Name)
                VALUES(@Id, N'VendorProductCreatedIntegrationEventHandler');
            """, new
        {
            message.Id,
            message.OccurredOnUtc,
            Type = nameof(VendorProductCreatedIntegrationEvent),
            Content = JsonConvert.SerializeObject(message, SerializerSettings.Instance),
            processed
        }, cancellationToken: token));
    }

    private static async Task WaitForStatusAsync(SqlConnection sql, Guid eventId, int status, CancellationToken token)
    {
        while (!await sql.ExecuteScalarAsync<bool>(new CommandDefinition("""
            SELECT CONVERT(bit, CASE WHEN EXISTS (
                SELECT 1 FROM catalog.InboxMessages WHERE EventId=@eventId AND Status=@status
            ) THEN 1 ELSE 0 END);
            """, new { eventId, status }, cancellationToken: token)))
        {
            await Task.Delay(50, token);
        }
    }

    private static Task<int> CountProjectionAsync(SqlConnection sql, Guid vendorProductId, CancellationToken token) =>
        sql.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM catalog.VendorProductReadModels WHERE VendorProductId=@vendorProductId;
            """, new { vendorProductId }, cancellationToken: token));

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class FailFirstProjectionSave(Guid id) : SaveChangesInterceptor
    {
        private int failed;

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (result > 0 && eventData.Context!.ChangeTracker.Entries<VendorProductReadModel>()
                .Any(entry => entry.Entity.VendorProductId == id)
                && Interlocked.Exchange(ref failed, 1) == 0)
            {
                throw new DbUpdateException("Injected failure after writing the projection.");
            }

            return ValueTask.FromResult(result);
        }
    }
}
