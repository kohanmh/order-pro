using System.Data.Common;
using System.Threading.Channels;
using Dapper;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.IntegrationEvents;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Bootstrapper;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Engagement.PublicApi;
using Quartz;
using Quartz.Impl.Matchers;
using StackExchange.Redis;
using OrderingOrder = OrderPro.Modules.Ordering.Domain.Orders.Order;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class FinanceOrderingMessagingTests
{
    [Fact]
    public async Task Ordering_saga_completes_after_finance_issues_one_invoice_for_duplicate_delivery()
    {
        string? connection = Environment.GetEnvironmentVariable("ORDERPRO_FINANCE_TEST_SQLSERVER");
        string? rabbit = Environment.GetEnvironmentVariable("ORDERPRO_FINANCE_TEST_RABBITMQ");
        string? redis = Environment.GetEnvironmentVariable("ORDERPRO_FINANCE_TEST_REDIS");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection) || string.IsNullOrWhiteSpace(rabbit) || string.IsNullOrWhiteSpace(redis),
            "Use dedicated SQL Server, RabbitMQ and Redis fixtures.");
        var admin = new SqlConnectionStringBuilder(connection) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        Assert.Equal("127.0.0.1", new Uri(rabbit).Host);
        Assert.StartsWith("127.0.0.1:", redis, StringComparison.Ordinal);
        Assert.Equal("invoice-issuance-requested-integration-event",
            KebabCaseEndpointNameFormatter.Instance.Consumer<IntegrationEventConsumer<InvoiceIssuanceRequestedIntegrationEvent>>());
        string database = $"OrderProFinance_{Guid.NewGuid():N}";
        var fixture = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        CancellationToken ct = deadline.Token;
        try
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder();
            builder.Configuration["ConnectionStrings:WriteDatabase"] = fixture.ConnectionString;
            builder.Configuration["ConnectionStrings:ReadDatabase"] = fixture.ConnectionString;
            builder.Configuration["Finance:Messaging:Unified:Delivery:PollMilliseconds"] = "200";
            builder.Configuration["Finance:Messaging:Unified:Delivery:MaxAttempts"] = "3";
            builder.Configuration["Finance:Messaging:Unified:Delivery:InitialRetryMilliseconds"] = "100";
            builder.Configuration["Ordering:Messaging:Unified:Delivery:BatchSize"] = "20";
            builder.Configuration["Ordering:Messaging:Unified:Delivery:PollMilliseconds"] = "200";


            builder.Services.AddApplication([FinanceModule.ApplicationAssembly, System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Application")]);
            builder.Services.AddFinanceModule(builder.Configuration);
            builder.Services.AddOrderingModule(builder.Configuration);
            builder.Services.AddSingleton<IDbConnectionFactory>(new DbConnectionFactory(fixture.ConnectionString));
            builder.Services.AddScoped<InsertOutboxMessagesInterceptor>();
            builder.Services.AddQuartz();
            var interruption = new InterruptFirstInvoiceInsert();
            builder.Services.AddDbContext<FinanceDbContext>(options => options.AddInterceptors(interruption));
            builder.Services.AddSingleton<IDateTimeProvider, Clock>();
            builder.Services.AddSingleton<Signals>();
            builder.Services.AddSingleton<IEngagementReservationApi>(new NoDiscountReservations());
            builder.Services.AddSingleton<OrderPro.Modules.Ordering.Application.Abstractions.Inventory.IOrderStockReservationCoordinator, LegacyStockCoordinator>();
            builder.Services.AddMassTransit(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                FinanceModule.ConfigureConsumers(builder.Configuration)(registration, "test");
                OrderingModule.ConfigureConsumers(redis, builder.Configuration)(registration, "test");
                registration.AddConsumer<ReservationObserver>();
                registration.AddConsumer<InvoiceRequestObserver>();
                registration.AddConsumer<CompletionObserver>();
                registration.AddConsumer<ReleaseObserver>();
                registration.UsingRabbitMq((context, bus) =>
                {
                    bus.Host(new Uri(rabbit));
                    bus.UseMessageRetry(retry => retry.Interval(4, TimeSpan.FromMilliseconds(200)));
                    bus.ConfigureEndpoints(context);
                });
            });
            using IHost host = builder.Build();
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<FinanceDbContext>().Database.MigrateAsync(ct);
                await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.MigrateAsync(ct);
            }
            var abandonedId = Guid.NewGuid();
            await using (var setup = new SqlConnection(fixture.ConnectionString))
            {
                await setup.ExecuteAsync(new CommandDefinition("""
                    INSERT finance.InboxMessages (Id, Type, Content, MessageId, EventId, SourceModule, HandlerKey, Status, LeaseId, LeaseUntilUtc)
                    VALUES (@abandonedId, @contract, N'{', @abandonedId, @abandonedId, N'ordering',
                        N'finance.invoice-issuance-requested', 1, NEWID(), DATEADD(second, -5, SYSUTCDATETIME()));
                    """, new { abandonedId, contract = MessageUrn.ForTypeString<InvoiceIssuanceRequestedIntegrationEvent>() }, cancellationToken: ct));
            }
            await host.StartAsync(ct);
            try
            {
                IBus bus = host.Services.GetRequiredService<IBus>();
                Signals signals = host.Services.GetRequiredService<Signals>();
                var order = new OrderSubmittedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                    Guid.NewGuid(), Guid.NewGuid(), null, "customer", "store", "vendor", "", "", "", "", "",
                    100, 0, 0, 100, "IRR", null,
                    [new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, 100, 60, "", "", "product", "sku", "unit", "vendor", 0, 0, 0)]);
                await SeedOrderingOrder(order);
                // Submission now comes from the actual Ordering transactional domain and integration outboxes.
                Assert.Equal(order.OrderId, await signals.Reservations.Reader.ReadAsync(ct));
                await bus.Publish(new InventoryReservedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, order.OrderId), ct);
                InvoiceIssuanceRequestedIntegrationEvent request = await ReadInvoiceRequest(order.OrderId);
                await bus.Publish(request, ct);
                OrderCompletionRequestedIntegrationEvent firstCompletion = await signals.Completions.Reader.ReadAsync(ct);
                Assert.Equal(order.OrderId, firstCompletion.OrderId);
                Assert.True(interruption.InsertAttempts >= 2);

                await using var sql = new SqlConnection(fixture.ConnectionString);
                var ids = new { order.OrderId, EventId = request.Id };
                Guid invoiceId = await sql.QuerySingleAsync<Guid>(new CommandDefinition("""
                    SELECT Id FROM finance.Invoices WHERE OrderId=@OrderId AND TotalMinorUnits=100;
                    """, ids, cancellationToken: ct));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.InboxMessages
                    WHERE EventId=@EventId AND HandlerKey=N'finance.invoice-issuance-requested' AND Status=3;
                    """, ids, cancellationToken: ct)));
                using var confirmation = CancellationTokenSource.CreateLinkedTokenSource(ct);
                confirmation.CancelAfter(TimeSpan.FromSeconds(10));
                const string confirmations = """
                    SELECT COUNT(*) FROM finance.OutboxMessages WHERE EventKind=1
                    AND Type LIKE N'%InvoiceIssuedIntegrationEvent' AND Status=2;
                    """;
                while (await sql.ExecuteScalarAsync<int>(new CommandDefinition(confirmations, cancellationToken: confirmation.Token)) == 0)
                {
                    await Task.Delay(50, confirmation.Token);
                }
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(confirmations, cancellationToken: ct)));
                Assert.Equal(invoiceId, await sql.QuerySingleAsync<Guid>(new CommandDefinition("""
                    SELECT CONVERT(uniqueidentifier, JSON_VALUE(Content, '$.invoiceId'))
                    FROM finance.OutboxMessages WHERE EventKind=1 AND Type LIKE N'%InvoiceIssuedIntegrationEvent';
                    """, cancellationToken: ct)));
                using ConnectionMultiplexer redisConnection = await ConnectionMultiplexer.ConnectAsync(redis);


                var rejected = new OrderSubmittedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                    Guid.NewGuid(), Guid.NewGuid(), null, "customer", "store", "vendor", "", "", "", "", "",
                    0, 0, 0, 0, "IRR", null,
                    [new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, 100, 60, "", "", "product", "sku", "unit", "vendor", 0, 0, 0)]);
                await bus.Publish(rejected, ct);
                Assert.Equal(rejected.OrderId, await signals.Reservations.Reader.ReadAsync(ct));
                await bus.Publish(new InventoryReservedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, rejected.OrderId), ct);
                Assert.Equal(rejected.OrderId, await signals.Release.Task.WaitAsync(ct));
                await ReadInvoiceRequest(rejected.OrderId);
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM finance.Invoices WHERE OrderId=@OrderId;", new { rejected.OrderId }, cancellationToken: ct)));
                Assert.Contains("InventoryReleasePending", await ReadPersistedSaga(rejected.OrderId), StringComparison.Ordinal);
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.InboxMessages WHERE Id=@abandonedId AND Status=4
                        AND AttemptCount=1 AND DeadLetteredAtUtc IS NOT NULL AND LeaseId IS NULL AND LeaseUntilUtc IS NULL;
                    """, new { abandonedId }, cancellationToken: ct)));

                var recoverable = new OrderSubmittedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                    Guid.NewGuid(), Guid.NewGuid(), null, "customer", "store", "vendor", "", "", "", "", "",
                    300, 0, 0, 300, "IRR", null,
                    [new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, 300, 60, "", "", "product", "sku", "unit", "vendor", 0, 0, 0)]);
                interruption.Block(recoverable.OrderId);
                await SeedOrderingOrder(recoverable);
                // The recovered order also starts through the actual Ordering outbox.
                Assert.Equal(recoverable.OrderId, await signals.Reservations.Reader.ReadAsync(ct));
                await bus.Publish(new InventoryReservedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, recoverable.OrderId), ct);
                InvoiceIssuanceRequestedIntegrationEvent recoveryRequest = await ReadInvoiceRequest(recoverable.OrderId);
                var recoveryIds = new { recoverable.OrderId, EventId = recoveryRequest.Id };
                const string failedInbox = """
                    SELECT Id FROM finance.InboxMessages
                    WHERE EventId=@EventId AND MessageId=@EventId AND Status=4 AND AttemptCount=3 AND DeadLetteredAtUtc IS NOT NULL;
                    """;
                Guid? deadLetter;
                using (var wait = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    wait.CancelAfter(TimeSpan.FromSeconds(12));
                    do
                    {
                        deadLetter = await sql.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(failedInbox, recoveryIds,
                            cancellationToken: wait.Token));
                        if (deadLetter is null)
                        {
                            await Task.Delay(50, wait.Token);
                        }
                    } while (deadLetter is null);
                }
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM finance.Invoices WHERE OrderId=@OrderId;", recoveryIds, cancellationToken: ct)));

                interruption.Unblock();
                var recoveryOperation = Guid.NewGuid();
                await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
                {
                    UnifiedMessagingRecovery<FinanceDbContext> recovery = scope.ServiceProvider
                        .GetRequiredService<UnifiedMessagingRecovery<FinanceDbContext>>();
                    Assert.True(await recovery.RequeueDeadLetterAsync(deadLetter.Value, recoveryOperation, outbox: false, ct));
                    Assert.False(await recovery.RequeueDeadLetterAsync(deadLetter.Value, recoveryOperation, outbox: false, ct));
                }
                OrderCompletionRequestedIntegrationEvent recoveredCompletion = await signals.Completions.Reader.ReadAsync(ct);
                Assert.Equal(recoverable.OrderId, recoveredCompletion.OrderId);

                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.InboxMessages
                    WHERE Id=@Id AND EventId=@EventId AND MessageId=@EventId AND Status=3 AND ProcessedOnUtc IS NOT NULL;
                    """, new { Id = deadLetter.Value, recoveryIds.EventId }, cancellationToken: ct)));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.IdempotencyRecords
                    WHERE OperationName=N'messaging-recovery' AND ScopeKey=N'operator'
                        AND IdempotencyKey=@key AND ResourceId=@messageId AND CompletedAtUtc IS NOT NULL;
                    """, new { key = recoveryOperation.ToString("D"), messageId = deadLetter.Value }, cancellationToken: ct)));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM finance.Invoices WHERE OrderId=@OrderId AND TotalMinorUnits=300;",
                    recoveryIds, cancellationToken: ct)));
                using (var settled = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    settled.CancelAfter(TimeSpan.FromSeconds(10));
                    const string unsettled = """
                        SELECT (SELECT COUNT(*) FROM finance.InboxMessages WHERE Status<>3 AND Id<>@abandonedId)
                             + (SELECT COUNT(*) FROM finance.OutboxMessages WHERE Status<>2);
                        """;
                    while (await sql.ExecuteScalarAsync<int>(new CommandDefinition(unsettled, new { abandonedId },
                        cancellationToken: settled.Token)) != 0)
                    {
                        await Task.Delay(50, settled.Token);
                    }
                }
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.OutboxMessages
                    WHERE EventKind=1 AND Status=2 AND Type LIKE N'%InvoiceIssuanceFailedIntegrationEvent';
                    """, cancellationToken: ct)));
                await VerifyOrderingCompletion(firstCompletion);
                await VerifyOrderingCompletion(recoveredCompletion);

                async Task VerifyOrderingCompletion(OrderCompletionRequestedIntegrationEvent completion)
                {
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(TimeSpan.FromSeconds(12));
                    Guid eventId = completion.Id;
                    const string completed = """
                        SELECT COUNT(*) FROM ordering.InboxMessages
                        WHERE EventId=@eventId AND Status=3 AND ProcessedOnUtc IS NOT NULL AND Error IS NULL;
                        """;
                    while (await sql.ExecuteScalarAsync<int>(new CommandDefinition(completed, new { eventId },
                        cancellationToken: wait.Token)) == 0)
                    {
                        await Task.Delay(50, wait.Token);
                    }
                    const string sent = """
                        SELECT COUNT(*) FROM ordering.OutboxMessages
                        WHERE EventKind=1 AND Status=2 AND Type LIKE N'%OrderCompletedIntegrationEvent'
                          AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(Content, '$.orderId'))=@OrderId;
                        """;
                    while (await sql.ExecuteScalarAsync<int>(new CommandDefinition(sent, new { completion.OrderId }, cancellationToken: wait.Token)) != 1)
                    {
                        await Task.Delay(50, wait.Token);
                    }
                    Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM ordering.OutboxMessages
                        WHERE EventKind=1 AND Status=2 AND Type LIKE N'%OrderSubmittedIntegrationEvent'
                          AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(Content, '$.orderId'))=@OrderId;
                        """, new { completion.OrderId }, cancellationToken: wait.Token)));
                    // The real broker consumer must receive the completion and finalize the Redis saga.
                    IServer server = redisConnection.GetServer(redisConnection.GetEndPoints().Single());
                    while (true)
                    {
                        bool exists = false;
                        await foreach (RedisKey key in server.KeysAsync().WithCancellation(wait.Token))
                        {
                            exists |= key.ToString().Replace("-", "", StringComparison.Ordinal)
                                .Contains(completion.OrderId.ToString("N"), StringComparison.OrdinalIgnoreCase);
                        }
                        if (!exists) { break; }
                        await Task.Delay(50, wait.Token);
                    }
                    var identity = new { completion.OrderId, key = $"complete-order:{completion.OrderId:D}" };
                    Assert.Equal((int)OrderStatus.Approved, await sql.QuerySingleAsync<int>(new CommandDefinition(
                        "SELECT Status FROM ordering.Orders WHERE Id=@OrderId;", identity, cancellationToken: ct)));
                    Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM ordering.OrderStatusHistory WHERE OrderId=@OrderId AND IdempotencyKey=@key;
                        """, identity, cancellationToken: ct)));
                    Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM ordering.OutboxMessages
                        WHERE EventKind=0 AND Type=N'OrderPro.Modules.Ordering.Domain.Orders.Events.OrderCompletedDomainEvent'
                          AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(Content, '$.orderId'))=@OrderId;
                        """, identity, cancellationToken: ct)));
                }

                async Task SeedOrderingOrder(OrderSubmittedIntegrationEvent message)
                {
                    await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
                    OrderingDbContext db = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
                    OrderingOrder seeded = OrderingOrder.Create(message.UserId, message.CustomerId, DateTime.UtcNow, orderId: message.OrderId).Value;
                    seeded.CaptureCheckoutSnapshot("fixture", "recipient", "", "customer", "store", "vendor", "", "", "", "", "");
                    Assert.True(seeded.AddLine(message.Lines[0].ProductId, Guid.NewGuid(), Guid.NewGuid(), 1,
                        message.Lines[0].UnitPriceMinorUnits, "IRR", DateTime.UtcNow, DateTime.UtcNow.Date, null).IsSuccess);
                    Assert.True(seeded.Submit().IsSuccess);
                    // Keep the submitted domain event for the real shared outbox.
                    db.Add(seeded);
                    await scope.ServiceProvider.GetRequiredService<OrderPro.Modules.Ordering.Application.Abstractions.Data.IUnitOfWork>().SaveChangesAsync(ct);
                }

                async Task<InvoiceIssuanceRequestedIntegrationEvent> ReadInvoiceRequest(Guid orderId)
                {
                    InvoiceIssuanceRequestedIntegrationEvent message;
                    do
                    {
                        message = await signals.InvoiceRequests.Reader.ReadAsync(ct);
                    } while (message.OrderId != orderId);
                    return message;
                }

                async Task<string> ReadPersistedSaga(Guid orderId)
                {
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(TimeSpan.FromSeconds(8));
                    IServer server = redisConnection.GetServer(redisConnection.GetEndPoints().Single());
                    IDatabase store = redisConnection.GetDatabase();
                    while (true)
                    {
                        await foreach (RedisKey key in server.KeysAsync().WithCancellation(wait.Token))
                        {
                            if (!key.ToString().Replace("-", "", StringComparison.Ordinal)
                                .Contains(orderId.ToString("N"), StringComparison.OrdinalIgnoreCase)
                                || await store.KeyTypeAsync(key) != RedisType.String)
                            {
                                continue;
                            }

                            RedisValue stored = await store.StringGetAsync(key);
                            if (stored.ToString().Contains("OrderCompletionPending", StringComparison.Ordinal)
                                || stored.ToString().Contains("InventoryReleasePending", StringComparison.Ordinal))
                            {
                                return stored.ToString();
                            }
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
            using var pooled = new SqlConnection(fixture.ConnectionString);
            SqlConnection.ClearPool(pooled);
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync($"""
                IF DB_ID(N'{database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END;
                """);
        }
    }

    private sealed class NoDiscountReservations : IEngagementReservationApi
    {
        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<EngagementStaleReservation>>([]);
        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No discounts were reserved.");
        public Task<EngagementReservationCommitResult> CommitReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No discounts were reserved.");
        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No discounts were reserved.");
        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No discounts were reserved.");
        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No discounts were reserved.");
    }

    internal sealed class Signals
    {
        public Channel<Guid> Reservations { get; } = Channel.CreateUnbounded<Guid>();
        public Channel<InvoiceIssuanceRequestedIntegrationEvent> InvoiceRequests { get; } = Channel.CreateUnbounded<InvoiceIssuanceRequestedIntegrationEvent>();
        public Channel<OrderCompletionRequestedIntegrationEvent> Completions { get; } = Channel.CreateUnbounded<OrderCompletionRequestedIntegrationEvent>();
        public TaskCompletionSource<Guid> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    internal sealed class ReservationObserver(Signals signals) : IConsumer<InventoryReservationRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<InventoryReservationRequestedIntegrationEvent> context)
        {
            signals.Reservations.Writer.TryWrite(context.Message.OrderId);
            return Task.CompletedTask;
        }
    }

    internal sealed class InvoiceRequestObserver(Signals signals) : IConsumer<InvoiceIssuanceRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<InvoiceIssuanceRequestedIntegrationEvent> context)
        {
            signals.InvoiceRequests.Writer.TryWrite(context.Message);
            return Task.CompletedTask;
        }
    }

    internal sealed class CompletionObserver(Signals signals) : IConsumer<OrderCompletionRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<OrderCompletionRequestedIntegrationEvent> context)
        {
            signals.Completions.Writer.TryWrite(context.Message);
            return Task.CompletedTask;
        }
    }

    internal sealed class ReleaseObserver(Signals signals) : IConsumer<InventoryReleaseRequestedIntegrationEvent>
    {
        public Task Consume(ConsumeContext<InventoryReleaseRequestedIntegrationEvent> context)
        {
            signals.Release.TrySetResult(context.Message.OrderId);
            return Task.CompletedTask;
        }
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    private sealed class IntegrationEventConsumer<T> : IConsumer<T> where T : class
    {
        public Task Consume(ConsumeContext<T> context) => throw new NotSupportedException();
    }

    private sealed class InterruptFirstInvoiceInsert : DbCommandInterceptor
    {
        private int _insertAttempts;
        private string? _blockedInvoiceKey;
        public int InsertAttempts => Volatile.Read(ref _insertAttempts);

        public void Block(Guid orderId) => Volatile.Write(ref _blockedInvoiceKey, $"place-order-invoice:{orderId:D}");

        public void Unblock() => Volatile.Write(ref _blockedInvoiceKey, null);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            string? key = Volatile.Read(ref _blockedInvoiceKey);
            if (key is not null && command.CommandText.Contains("FROM [finance].[PaymentLedger]", StringComparison.Ordinal)
                && command.Parameters.Cast<DbParameter>().Any(parameter => Equals(parameter.Value, key)))
            {
                throw new InvalidOperationException("Fixture blocked one invoice until authorized operator recovery.");
            }
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO [finance].[Invoices]", StringComparison.Ordinal)
                && Interlocked.Increment(ref _insertAttempts) == 1)
            {
                await result.DisposeAsync();
                throw new InvalidOperationException("Fixture interrupted the inbox transaction after executing the invoice insert.");
            }
            return result;
        }
    }
    // The test simulates the legacy asynchronous Inventory participant. Atomic calls must never occur.
    private sealed class LegacyStockCoordinator : OrderPro.Modules.Ordering.Application.Abstractions.Inventory.IOrderStockReservationCoordinator
    {
        public bool IsDistributorAtomicReservationEnabled => false;
        public Task<OrderPro.BuildingBlocks.Domain.Result> ReserveAsync(OrderingOrder order, IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected atomic reservation.");
        public Task<OrderPro.BuildingBlocks.Domain.Result> CancelBeforeDispatchAsync(Guid orderId, Guid? vendorOrderId, string reasonCode, string idempotencyKey, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected atomic cancellation.");
        public Task<OrderPro.BuildingBlocks.Domain.Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected atomic completion.");
        public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected atomic lookup.");
    }
}
