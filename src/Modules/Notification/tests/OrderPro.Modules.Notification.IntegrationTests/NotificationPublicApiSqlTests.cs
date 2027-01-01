using OrderPro.Modules.MarketingIntel.Bootstrapper;
using OrderPro.Modules.Engagement.Bootstrapper;
using System.Buffers.Text;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Dapper;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Infrastructure;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Identity.PublicApi.Notifications;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.Modules.MarketingIntel.Infrastructure;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;
using OrderPro.Modules.Notification.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Infrastructure;

namespace OrderPro.Modules.Notification.IntegrationTests;

public sealed class NotificationPublicApiSqlTests
{
    [Fact]
    public async Task Real_module_adapters_authorize_and_commit_through_their_owned_handlers()
    {
        string? connection = Environment.GetEnvironmentVariable("ORDERPRO_NOTIFICATION_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Assert.Skip("Use the disposable loopback SQL Server fixture.");
        }

        var admin = new SqlConnectionStringBuilder(connection) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderProNotif_{Guid.NewGuid():N}";
        var sql = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        string internalKey = Guid.NewGuid().ToString("N");
        string fixtureReader = $"notification_read_{Guid.NewGuid():N}";
        string fixturePassword = $"Fixture!{Guid.NewGuid():N}";
        using var time = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        time.CancelAfter(TimeSpan.FromSeconds(75));
        CancellationToken ct = time.Token;
        try
        {
            await using (SqlConnection fixtureMaster = new(admin.ConnectionString))
            {
                await fixtureMaster.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{fixtureReader}] WITH PASSWORD = '{fixturePassword}';", cancellationToken: ct));
            }
            HostApplicationBuilder builder = Host.CreateApplicationBuilder();
            builder.Configuration["ConnectionStrings:WriteDatabase"] = sql.ConnectionString;
            builder.Configuration["ConnectionStrings:ReadDatabase"] =
                new SqlConnectionStringBuilder(sql.ConnectionString) { UserID = fixtureReader, Password = fixturePassword }.ConnectionString;
            foreach (string key in new[]
            {
                "Identity:InternalApiKey", "Notification:Identity:InternalApiKey", "MarketingIntel:InternalApiKey",
                "Notification:MarketingIntel:InternalApiKey", "Notification:InternalApiKey", "FieldSales:Notification:InternalApiKey"
            })
            {
                builder.Configuration[key] = internalKey;
            }

            const string unrouted = "http://127.0.0.1:1/";
            builder.Configuration["Notification:MarketingIntel:BaseUrl"] = unrouted;
            builder.Configuration["SalesAi:Identity:BaseUrl"] = unrouted;
            builder.Configuration["SalesAi:Ordering:BaseUrl"] = unrouted;
            builder.Configuration["SalesAi:MarketingIntel:BaseUrl"] = unrouted;
            builder.Services.AddApplication([
                NotificationModule.ApplicationAssembly, Modules.Identity.Application.AssemblyReference.Assembly,
                Modules.MarketingIntel.Application.AssemblyReference.Assembly]);
            builder.Services.AddIdentityModule(builder.Configuration);
            builder.Services.AddMarketingIntelModule(builder.Configuration);
            builder.Services.AddFieldSalesModule(builder.Configuration);
            builder.Services.AddSalesAiModule(builder.Configuration);
            builder.Services.AddEngagementModule(builder.Configuration);
            builder.Services.AddAssistantModule(builder.Configuration);
            builder.Services.AddNotificationModule(builder.Configuration);
            builder.Services.AddSingleton<InsertOutboxMessagesInterceptor>();
            builder.Services.AddSingleton<IDateTimeProvider, FixtureClock>();
            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, FixtureBearer>(JwtBearerDefaults.AuthenticationScheme, null);
            builder.Services.AddAuthorization(options => options.AddPolicy("notification-send",
                policy => policy.RequireAuthenticatedUser().RequireClaim("fixture-permission", "notification-send")));
            builder.Services.RemoveAll<IChannelSender>();
            var push = new Sink(NotificationChannel.Push);
            var sms = new Sink(NotificationChannel.Sms);
            builder.Services.AddSingleton<IChannelSender>(push);
            builder.Services.AddSingleton<IChannelSender>(sms);
            using IHost host = builder.Build();

            DateTime now = DateTime.UtcNow;
            var user = User.Create("Fixture", "User", "fixture@example.invalid", "09121234567", null, now);
            PushSubscription subscription = PushSubscription.Register(user.Id, "https://push.example.invalid/fixture",
                Base64Url.EncodeToString([4, .. new byte[64]]), Base64Url.EncodeToString(new byte[16]), now).Value;
            const string campaign = "fixture-campaign";
            await using (AsyncServiceScope setup = host.Services.CreateAsyncScope())
            {
                IdentityDbContext identity = setup.ServiceProvider.GetRequiredService<IdentityDbContext>();
                await identity.Database.MigrateAsync(ct);
                identity.AddRange(user, subscription);
                await setup.ServiceProvider.GetRequiredService<OrderPro.Modules.Identity.Application.Abstractions.Data.IUnitOfWork>().SaveChangesAsync(ct);
                MarketingIntelDbContext marketing = setup.ServiceProvider.GetRequiredService<MarketingIntelDbContext>();
                await marketing.Database.MigrateAsync(ct);
                var callback = ChannelDeliveryLog.Queue(user.Id, IntelChannel.Push, null, null, now);
                callback.ApplyCallback(Modules.MarketingIntel.Domain.Campaigns.DeliveryStatus.Queued, null, campaign, null, now);
                setup.ServiceProvider.GetRequiredService<IChannelDeliveryLogCommandRepository>().Add(callback);
                setup.ServiceProvider.GetRequiredService<IConsentRecordCommandRepository>().Add(ConsentRecord.Record(user.Id, subscription.Endpoint,
                    IntelChannel.Push, ConsentDecision.Granted, now));
                await setup.ServiceProvider.GetRequiredService<OrderPro.Modules.MarketingIntel.Application.Abstractions.Data.IUnitOfWork>().SaveChangesAsync(ct);
                await setup.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
            }

            await using (SqlConnection fixtureWriter = new(sql.ConnectionString))
            {
                await fixtureWriter.ExecuteAsync(new CommandDefinition($"CREATE USER [{fixtureReader}] FOR LOGIN [{fixtureReader}]; GRANT SELECT ON SCHEMA::[identity] TO [{fixtureReader}]; GRANT SELECT ON SCHEMA::[notification] TO [{fixtureReader}]; GRANT SELECT ON SCHEMA::[marketingintel] TO [{fixtureReader}];", cancellationToken: ct));
            }
            await using var read = new SqlConnection(sql.ConnectionString);
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                IIdentityNotificationDirectoryApi identity = services.GetRequiredService<IIdentityNotificationDirectoryApi>();
                Assert.True((await identity.GetContactsAsync("invalid", [user.Id], ct)).IsFailure);
                Assert.True((await identity.GetActiveSubscriptionsAsync("invalid", Guid.Empty, 1, ct)).IsFailure);
                Assert.True((await identity.DeactivateSubscriptionAsync("invalid", subscription.Id, ct)).IsFailure);
                IIdentityDirectory directory = services.GetRequiredService<IIdentityDirectory>();
                Assert.Equal(user.Email, Assert.Single((await directory.GetContactsAsync([user.Id, user.Id, Guid.NewGuid()], ct)).Value).Email);
                Assert.Equal(subscription.Id, Assert.Single((await directory.GetActiveSubscriptionsAsync(Guid.Empty, 1, ct)).Value).Id);
                IMarketingDeliveryApi marketing = services.GetRequiredService<IMarketingDeliveryApi>();
                Assert.True((await marketing.EvaluateAsync("invalid", user.Id, subscription.Endpoint, DeliveryChannel.Push, ct)).IsFailure);
                Assert.True((await marketing.RecordOutcomeAsync("invalid", campaign, DeliveryOutcome.Failed, null, null, ct)).IsFailure);
                Assert.True((await marketing.RecordOutcomeAsync(internalKey, "missing", DeliveryOutcome.Sent, null, null, ct)).IsFailure);

                IHttpContextAccessor http = services.GetRequiredService<IHttpContextAccessor>();
                IVisitSmsClient visit = services.GetRequiredService<IVisitSmsClient>();
                INotificationClient engagement = services.GetRequiredService<INotificationClient>();
                IAssistantOutbound assistant = services.GetRequiredService<IAssistantOutbound>();

                Assert.False(await visit.EnqueueAsync(user.Id, "fixture visit", "fixture-sms", ct));
                SetActor(http, services, user.Id, allowed: false);
                Assert.False(await visit.EnqueueAsync(user.Id, "fixture visit", "fixture-sms", ct));
                Assert.True((await engagement.EnqueuePushAsync(false, [user.Id], "Title", "Body", null, null,
                    campaign, "fixture-campaign-key", "fixture-regular", ct)).IsFailure);
                Assert.True((await assistant.NotifyVisitFollowupAsync(Guid.NewGuid(), "offer_ready", "fixture-regular", ct)).IsFailure);

                INotificationReminderApi reminder = services.GetRequiredService<INotificationReminderApi>();
                Assert.True((await reminder.EnqueueGpsReminderAsync("invalid",
                    new([user.Id], "Reminder", "Body", "/", null, "fixture-gps"), ct)).IsFailure);
                Assert.Equal(0, await read.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM notification.Deliveries", cancellationToken: ct)));

                Assert.True((await assistant.NotifyVisitFollowupAsync(user.Id, "offer_ready", "fixture-regular", ct)).IsSuccess);
                await using AsyncServiceScope permitted = host.Services.CreateAsyncScope();
                SetActor(http, permitted.ServiceProvider, user.Id, allowed: true);
                Assert.True(await visit.EnqueueAsync(user.Id, "fixture visit", "fixture-sms", ct));
                Assert.Equal(1, (await engagement.EnqueuePushAsync(true, [], "Title", "Body", null, null,
                    campaign, "fixture-campaign-key", "fixture-permitted", ct)).Value);
                IVisitorGpsReminderNotifier gps = services.GetRequiredService<IVisitorGpsReminderNotifier>();
                Assert.True((await gps.SendAsync(new([user.Id], "Reminder", "Body", "/", "fixture-gps", "fixture-gps"), ct)).IsSuccess);

                using var canceled = new CancellationTokenSource();
                await canceled.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    visit.EnqueueAsync(user.Id, "fixture visit", "never-queued", canceled.Token));
                http.HttpContext = null;
            }

            Assert.Equal(5, await read.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM notification.Deliveries WHERE UserId=@Id", new { user.Id }, cancellationToken: ct)));
            Assert.Equal(4, await read.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM notification.Deliveries WHERE Actor=@Actor", new { Actor = user.Id.ToString() }, cancellationToken: ct)));
            Assert.Equal(1, await read.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM notification.Deliveries WHERE Actor=N'fieldsales-gps-reminder'", cancellationToken: ct)));
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                Assert.Equal(5, (await sender.Send(new ProcessDueDeliveriesCommand(10), ct)).Value);
                IIdentityDirectory directory = scope.ServiceProvider.GetRequiredService<IIdentityDirectory>();
                await directory.DeactivateSubscriptionAsync(subscription.Id, ct);
                Assert.Empty((await directory.GetActiveSubscriptionsAsync(Guid.Empty, 10, ct)).Value);
            }

            Assert.Equal(3, push.Count);
            Assert.Equal(1, sms.Count);
            Assert.Equal("Sent", await read.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT Status FROM marketingintel.ChannelDeliveryLogs WHERE ExternalId=@campaign", new { campaign }, cancellationToken: ct)));
            Assert.Equal("Failed", await read.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT Status FROM notification.Deliveries WHERE Purpose=N'Marketing' AND Channel=N'Sms'", cancellationToken: ct)));
            Assert.False(await read.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT IsActive FROM [identity].[PushSubscriptions] WHERE Id=@Id", new { subscription.Id }, cancellationToken: ct)));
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
                IF SUSER_ID(N'{fixtureReader}') IS NOT NULL DROP LOGIN [{fixtureReader}];
                """);
        }
    }

    private static void SetActor(IHttpContextAccessor accessor, IServiceProvider services, Guid id, bool allowed)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Authorization = allowed ? "Bearer fixture-permitted" : "Bearer fixture-regular";
        context.Request.Headers["X-Fixture-Actor"] = id.ToString();
        accessor.HttpContext = context;
    }

    private sealed class FixtureBearer(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string header = Request.Headers.Authorization.ToString();
            if (header is not ("Bearer fixture-permitted" or "Bearer fixture-regular")
                || !Guid.TryParse(Request.Headers["X-Fixture-Actor"].ToString(), out Guid actor))
            {
                return Task.FromResult(AuthenticateResult.Fail("Invalid fixture identity"));
            }

            var identity = new ClaimsIdentity([new Claim("sub", actor.ToString())], Scheme.Name);
            if (header == "Bearer fixture-permitted")
            {
                identity.AddClaim(new Claim("fixture-permission", "notification-send"));
            }

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => UtcNow;
    }

    private sealed class Sink(NotificationChannel channel) : IChannelSender
    {
        public NotificationChannel Channel => channel;
        public int Count { get; private set; }

        public Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Count++;
            return Task.FromResult(new ChannelSendResult(ProviderOutcome.Sent, null));
        }
    }
}
