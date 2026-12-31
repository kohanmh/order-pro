using System.Collections.Concurrent;
using System.Buffers.Text;
using Dapper;
using MassTransit;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;
using Newtonsoft.Json;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;
using OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;
using OrderPro.Modules.Notification.IntegrationEvents;
using OrderPro.Modules.Notification.PublicApi;
using OrderPro.Modules.Finance.IntegrationEvents;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

namespace OrderPro.Modules.Notification.IntegrationTests;

public sealed class NotificationProviderTests
{
    [Fact]
    public async Task Unified_notification_delivery_recovers_and_dispatches_only_to_the_fixture_sink()
    {
        string? sqlConnection = Environment.GetEnvironmentVariable("ORDERPRO_NOTIFICATION_TEST_SQLSERVER");
        string? rabbit = Environment.GetEnvironmentVariable("ORDERPRO_NOTIFICATION_TEST_RABBITMQ");
        if (string.IsNullOrWhiteSpace(sqlConnection) || string.IsNullOrWhiteSpace(rabbit))
        {
            Assert.Skip("Use loopback SQL Server and RabbitMQ fixtures.");
        }
        var admin = new SqlConnectionStringBuilder(sqlConnection) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        Assert.Equal("127.0.0.1", new Uri(rabbit).Host);
        string database = $"OrderProNotif_{Guid.NewGuid():N}";
        string reader = $"notification_read_{Guid.NewGuid():N}";
        string password = $"Fixture!{Guid.NewGuid():N}";
        var fixture = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        var read = new SqlConnectionStringBuilder(fixture.ConnectionString) { UserID = reader, Password = password };
        using var time = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        time.CancelAfter(TimeSpan.FromSeconds(60));
        CancellationToken ct = time.Token;
        try
        {
            var clock = new FixtureClock();
            var directory = new FixtureDirectory();
            var sms = new Sink(NotificationChannel.Sms);
            var email = new Sink(NotificationChannel.Email);
            var push = new Sink(NotificationChannel.Push);
            HostApplicationBuilder builder = Host.CreateApplicationBuilder();
            builder.Configuration["ConnectionStrings:WriteDatabase"] = fixture.ConnectionString;
            builder.Configuration["ConnectionStrings:ReadDatabase"] = read.ConnectionString;
            builder.Configuration["Notification:Messaging:Unified:Delivery:PollMilliseconds"] = "100";
            builder.Configuration["Notification:Messaging:Unified:Delivery:MaxAttempts"] = "2";
            builder.Configuration["Notification:Messaging:Unified:Delivery:InitialRetryMilliseconds"] = "50";
            builder.Services.AddApplication([NotificationModule.ApplicationAssembly]);
            builder.Services.AddNotificationModule(builder.Configuration);
            // The integration fixture deliberately removes all HTTP and transport adapters.
            builder.Services.RemoveAll<IChannelSender>();
            builder.Services.RemoveAll<IIdentityDirectory>();
            builder.Services.RemoveAll<IMarketingGate>();
            builder.Services.RemoveAll<ICampaignOutcomeClient>();
            builder.Services.AddSingleton<IChannelSender>(sms);
            builder.Services.AddSingleton<IChannelSender>(email);
            builder.Services.AddSingleton<IChannelSender>(push);
            builder.Services.AddSingleton<IIdentityDirectory>(directory);
            builder.Services.AddSingleton<IIdentityUserDirectoryApi>(directory);
        builder.Services.AddSingleton<IIdentityRuntimeSettingsApi>(directory);
            builder.Services.AddSingleton<IMarketingGate, FixtureMarketing>();
            builder.Services.AddSingleton<ICampaignOutcomeClient, FixtureOutcome>();
            builder.Services.AddSingleton<IDateTimeProvider>(clock);
            builder.Services.AddMassTransit(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                NotificationModule.ConfigureConsumers(builder.Configuration)(registration, "fixture");
                registration.AddSagaStateMachine<PlaceOrderSaga, PlaceOrderSagaState>().InMemoryRepository();
                registration.AddConfigureEndpointsCallback((context, _, endpoint) => endpoint.UseInMemoryOutbox(context));
                registration.UsingRabbitMq((context, bus) =>
                {
                    bus.Host(new Uri(rabbit));
                    bus.ConfigureEndpoints(context);
                });
            });
            using IHost host = builder.Build();
            await using var sql = new SqlConnection(fixture.ConnectionString);
            var previousEvent = new OrderPlacedNotificationRequestedIntegrationEvent(Guid.NewGuid(), clock.UtcNow,
                Guid.NewGuid(), Guid.NewGuid(), 10, "IRR");
            await using (AsyncServiceScope setup = host.Services.CreateAsyncScope())
            {
                NotificationDbContext db = setup.ServiceProvider.GetRequiredService<NotificationDbContext>();
                const string legacy = "20261129052903_AddRetryAndDeadLetterFieldsToInbox";
                IMigrator migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(legacy, ct);
                await sql.ExecuteAsync(new CommandDefinition("""
                    INSERT notification.InboxMessages (Id, Type, Content, OccurredOnUtc)
                    VALUES (@Id, N'OrderPlacedNotificationRequestedIntegrationEvent', @Content, @OccurredOnUtc);
                    """, new { previousEvent.Id, Content = JsonConvert.SerializeObject(previousEvent, SerializerSettings.Instance),
                    previousEvent.OccurredOnUtc }, cancellationToken: ct));
                SqlException pendingInbox = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: ct));
                Assert.Equal(51402, pendingInbox.Number);
                await sql.ExecuteAsync(new CommandDefinition("""
                    UPDATE notification.InboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@Id;
                    INSERT notification.InboxMessageConsumers (InboxMessageId, Name)
                    VALUES (@Id, N'OrderPlacedNotificationRequestedIntegrationEventHandler');
                    """, new { previousEvent.Id }, cancellationToken: ct));
                await migrator.MigrateAsync(cancellationToken: ct);
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM notification_messaging_archive.InboxMessageConsumers WHERE InboxMessageId=@Id;
                    """, new { previousEvent.Id }, cancellationToken: ct)));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM notification.InboxMessages WHERE Id=@Id AND EventId=@Id AND MessageId=@Id AND Status=3;
                    """, new { previousEvent.Id }, cancellationToken: ct)));
                await migrator.MigrateAsync(legacy, ct);
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM notification.InboxMessageConsumers WHERE InboxMessageId=@Id;
                    """, new { previousEvent.Id }, cancellationToken: ct)));
                await migrator.MigrateAsync(cancellationToken: ct);
                Assert.False(db.Database.HasPendingModelChanges());
                Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
            }
            await using (var master = new SqlConnection(admin.ConnectionString))
            {
                await master.ExecuteAsync(new CommandDefinition(
                    $"CREATE LOGIN [{reader}] WITH PASSWORD=N'{password}';", cancellationToken: ct));
            }
            await sql.ExecuteAsync(new CommandDefinition($"""
                CREATE USER [{reader}] FOR LOGIN [{reader}];
                GRANT SELECT ON SCHEMA::notification TO [{reader}];
                DENY INSERT, UPDATE, DELETE ON SCHEMA::notification TO [{reader}];
                """, cancellationToken: ct));
            await host.StartAsync(ct);
            try
            {
                IBus bus = host.Services.GetRequiredService<IBus>();
                await bus.Publish(previousEvent, ct);
                var userId = Guid.NewGuid();
                var message = new OrderPlacedNotificationRequestedIntegrationEvent(Guid.NewGuid(), clock.UtcNow,
                    Guid.NewGuid(), userId, 100, "IRR");
                await bus.Publish(message, ct);
                await bus.Publish(message, ct);
                await WaitForInbox(message.Id, 3);
                string correlation = message.OrderId.ToString("D");
                var page = new GetAdminDeliveriesQuery(1, 20, "Sms", "Pending", correlation, null, null, correlation);
                PaginatedResult<DeliveryAdminResponse> pending = (await Send(page)).Value;
                Assert.Equal(1, pending.TotalCount);
                Guid deliveryId = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                    "SELECT Id FROM notification.Deliveries WHERE CorrelationId=@correlation;",
                    new { correlation }, cancellationToken: ct));
                DeliveryAdminResponse pendingRow = Assert.Single(pending.Items);
                Assert.Equal(deliveryId, pendingRow.Id);
                Assert.EndsWith("67", pendingRow.Destination, StringComparison.Ordinal);
                Assert.Contains("****", pendingRow.Destination, StringComparison.Ordinal);
                Result<int>[] dispatches = await Task.WhenAll(Send(new ProcessDueDeliveriesCommand(20)), Send(new ProcessDueDeliveriesCommand(20)));
                Assert.Equal(1, dispatches.Sum(result => result.Value));
                Assert.Equal(deliveryId, Assert.Single(sms.Attempts));
                Assert.Equal("Sent", await sql.QuerySingleAsync<string>(new CommandDefinition(
                    "SELECT Status FROM notification.Deliveries WHERE Id=@deliveryId;",
                    new { deliveryId }, cancellationToken: ct)));
                Assert.Equal(0, (await Send(new ProcessDueDeliveriesCommand(20))).Value);

                directory.Blocked = true;
                var recoverable = new OrderPlacedNotificationRequestedIntegrationEvent(Guid.NewGuid(), clock.UtcNow,
                    Guid.NewGuid(), userId, 200, "IRR");
                await bus.Publish(recoverable, ct);
                Guid dead = await WaitForInbox(recoverable.Id, 4);
                string recoveryCorrelation = recoverable.OrderId.ToString("D");
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.Deliveries WHERE CorrelationId=@recoveryCorrelation;",
                    new { recoveryCorrelation }, cancellationToken: ct)));
                directory.Blocked = false;
                var operation = Guid.NewGuid();
                await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
                {
                    UnifiedMessagingRecovery<NotificationDbContext> recovery = scope.ServiceProvider
                        .GetRequiredService<UnifiedMessagingRecovery<NotificationDbContext>>();
                    Assert.True(await recovery.RequeueDeadLetterAsync(dead, operation, outbox: false, ct));
                    Assert.False(await recovery.RequeueDeadLetterAsync(dead, operation, outbox: false, ct));
                }
                Assert.Equal(dead, await WaitForInbox(recoverable.Id, 3));

                var emailRequest = new EnqueueEmailCommand(null, ["fixture@example.invalid"], "fixture", "synthetic", "email", "mail");
                Assert.Equal(1, (await Send(emailRequest)).Value);
                Assert.Equal(1, (await Send(emailRequest)).Value);
                Assert.True((await Send(emailRequest with { Body = "changed" })).IsFailure);
                var pushRequest = new EnqueuePushCommand([userId], false, "fixture", "synthetic", "/", null, "push", "push");
                Assert.Equal(1, (await Send(pushRequest)).Value);
                await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
                {
                    INotificationApi api = scope.ServiceProvider.GetRequiredService<INotificationApi>();
                    Assert.Equal(1, (await api.EnqueueOtpAsync(["+989121234567"], "123456", "otp-fixture", ct)).Value);
                    Assert.Equal(1, (await api.EnqueueOtpAsync(["+989121234567"], "123456", "otp-fixture", ct)).Value);
                }
                email.NextOutcome = ProviderOutcome.Retry;
                Assert.Equal(4, (await Send(new ProcessDueDeliveriesCommand(20))).Value);
                Assert.Equal(1, (await Send(new GetAdminDeliveriesQuery(1, 20, "Email", "Pending", "email", null, null))).Value.TotalCount);
                clock.UtcNow = clock.UtcNow.AddMinutes(5);
                Assert.Equal(1, (await Send(new ProcessDueDeliveriesCommand(20))).Value);
                Assert.Equal(2, email.Attempts.Count);
                Assert.Single(push.Attempts);
                Assert.Equal(3, sms.Attempts.Count);
                Assert.Equal(5, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.Deliveries WHERE Status=N'Sent';", cancellationToken: ct)));
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.Deliveries WHERE CorrelationId=@legacy;",
                    new { legacy = previousEvent.OrderId.ToString("D") }, cancellationToken: ct)));
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.InboxMessages WHERE Status<>3;", cancellationToken: ct)));
                await using var isolatedRead = new SqlConnection(read.ConnectionString);
                SqlException permission = await Assert.ThrowsAsync<SqlException>(() => isolatedRead.ExecuteAsync(new CommandDefinition(
                    "UPDATE notification.Deliveries SET AttemptCount=0;", cancellationToken: ct)));
                Assert.Equal(229, permission.Number);
                await using AsyncServiceScope downgrade = host.Services.CreateAsyncScope();
                NotificationDbContext context = downgrade.ServiceProvider.GetRequiredService<NotificationDbContext>();
                SqlException guard = await Assert.ThrowsAsync<SqlException>(() => context.GetService<IMigrator>()
                    .MigrateAsync("20261129052903_AddRetryAndDeadLetterFieldsToInbox", ct));
                Assert.Equal(51404, guard.Number);

                // The genuine Ordering state machine publishes the actual Notification contract over RabbitMQ.
                var sagaOrderId = Guid.NewGuid();
                var published = new SagaPublications(sagaOrderId);
                using ConnectHandle observer = bus.ConnectPublishObserver(published);
                await bus.Publish(new OrderSubmittedIntegrationEvent(Guid.NewGuid(), clock.UtcNow, sagaOrderId,
                    userId, Guid.NewGuid(), null, "", "", "", "", "", "", "", "",
                    100, 0, 0, 100, "IRR", null, []), ct);
                await published.Reservation.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                await bus.Publish(new InventoryReservedIntegrationEvent(Guid.NewGuid(), clock.UtcNow, sagaOrderId), ct);
                await published.Invoice.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                await bus.Publish(new InvoiceIssuedIntegrationEvent(Guid.NewGuid(), clock.UtcNow, sagaOrderId, Guid.NewGuid()), ct);
                OrderPlacedNotificationRequestedIntegrationEvent fromOrdering =
                    await published.Notification.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                Assert.Equal(userId, fromOrdering.UserId);
                await WaitForInbox(fromOrdering.Id, 3);
                await bus.Publish(fromOrdering, ct);
                Assert.Equal(1, (await Send(new ProcessDueDeliveriesCommand(20))).Value);
                Assert.Equal("Sent", await sql.QuerySingleAsync<string>(new CommandDefinition(
                    "SELECT Status FROM notification.Deliveries WHERE CorrelationId=@id;",
                    new { id = sagaOrderId.ToString("D") }, cancellationToken: ct)));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.InboxMessages WHERE EventId=@Id AND Status=3;",
                    new { fromOrdering.Id }, cancellationToken: ct)));

                async Task<T> Send<T>(IRequest<T> request)
                {
                    await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
                    return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
                }

                async Task<Guid> WaitForInbox(Guid eventId, int status)
                {
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(TimeSpan.FromSeconds(10));
                    while (true)
                    {
                        Guid? id = await sql.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
                            SELECT Id FROM notification.InboxMessages WHERE EventId=@eventId AND MessageId=@eventId AND Status=@status;
                            """, new { eventId, status }, cancellationToken: wait.Token));
                        if (id.HasValue)
                        {
                            return id.Value;
                        }
                        await Task.Delay(50, wait.Token);
                    }
                }
            }
            finally
            {
                await host.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync($"""
                IF DB_ID(N'{database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END;
                IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}];
                """);
        }
    }

    private sealed class SagaPublications(Guid orderId) : IPublishObserver
    {
        public TaskCompletionSource Reservation { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Invoice { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<OrderPlacedNotificationRequestedIntegrationEvent> Notification { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PrePublish<T>(PublishContext<T> context) where T : class => Task.CompletedTask;

        public Task PostPublish<T>(PublishContext<T> context) where T : class
        {
            switch (context.Message)
            {
                case InventoryReservationRequestedIntegrationEvent reservation when reservation.OrderId == orderId:
                    Reservation.TrySetResult();
                    break;
                case InvoiceIssuanceRequestedIntegrationEvent invoice when invoice.OrderId == orderId:
                    Invoice.TrySetResult();
                    break;
                case OrderPlacedNotificationRequestedIntegrationEvent notification when notification.OrderId == orderId:
                    Notification.TrySetResult(notification);
                    break;
            }

            return Task.CompletedTask;
        }

        public Task PublishFault<T>(PublishContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    }

    private sealed class FixtureDirectory : IIdentityDirectory, IIdentityUserDirectoryApi, IIdentityRuntimeSettingsApi
    {
        private readonly Guid _subscription = Guid.NewGuid();
        private static readonly string PublicPoint = Base64Url.EncodeToString([4, .. new byte[64]]);
        private static readonly string Authentication = Base64Url.EncodeToString(new byte[16]);
        public volatile bool Blocked;

        public Task<Result<IReadOnlyList<DirectoryContact>>> GetContactsAsync(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Blocked
                ? Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable)
                : Result.Success<IReadOnlyList<DirectoryContact>>([.. userIds.Select(user => new DirectoryContact(user,
                    "+989121234567", "fixture@example.invalid", [new(_subscription, user, "https://push.example.invalid/fixture", PublicPoint, Authentication)]))]));

        public Task<Result<IReadOnlyList<DirectorySubscription>>> GetActiveSubscriptionsAsync(Guid afterId, int take,
            CancellationToken cancellationToken = default) => Task.FromResult(Result.Success<IReadOnlyList<DirectorySubscription>>([]));
        public Task DeactivateSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FixtureMarketing : IMarketingGate
    {
        public Task<MarketingDecision> EvaluateAsync(Delivery delivery, CancellationToken cancellationToken) =>
            Task.FromResult(new MarketingDecision(true, false, "fixture"));
    }

    private sealed class FixtureOutcome : ICampaignOutcomeClient
    {
        public Task NotifyAsync(Delivery delivery, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class Sink(NotificationChannel channel) : IChannelSender
    {
        public ConcurrentQueue<Guid> Attempts { get; } = new();
        public NotificationChannel Channel => channel;
        public ProviderOutcome NextOutcome { get; set; } = ProviderOutcome.Sent;
        public Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
        {
            Attempts.Enqueue(delivery.Id);
            ProviderOutcome outcome = NextOutcome;
            NextOutcome = ProviderOutcome.Sent;
            return Task.FromResult(new ChannelSendResult(outcome));
        }
    }
}
