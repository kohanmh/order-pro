using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.Audit;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.Modules.MarketingIntel.Domain.Models;
using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Domain.Webhooks;
using OrderPro.Modules.MarketingIntel.PublicApi.Events;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;
using OrderPro.Modules.Ordering.Bootstrapper;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.PublicApi.Intelligence;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.IntegrationTests.Sql;

public sealed class MarketingIntelSqlTests
{
    private const string Previous = "20261121040356_Create Database";
    private const string Current = "20270101001749_UnifyMarketingIntelInfrastructure";
    private const string Blacklist = "/v1/marketing-intel/blacklist";
    private const string Events = "/v1/marketing-intel/events";
    private const string ManageWebhooks = "marketing-intel-webhooks-manage";
    private const string WebhookTarget = "https://webhook.marketingintel.invalid/fixture";

    public static bool HasSqlFixture => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MARKETINGINTEL_TEST_SQL"));

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    public async Task Http_crud_and_event_replay_commit_independently_and_emit_one_fixture_webhook()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook);
        await app.StartAsync(ct);
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage anonymous = await client.GetAsync(Blacklist, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Add("X-Mi-Test-User", "fixture-user");

        Guid id = await PostIdAsync(client, Blacklist, new { destination = "test@marketingintel.invalid", reason = "isolated" }, ct);
        Assert.Equal("isolated", await fixture.ScalarAsync("SELECT Reason FROM [marketingintel].[BlacklistEntries] WHERE Id = @id", id, ct));
        JsonElement list = await client.GetFromJsonAsync<JsonElement>(Blacklist + "?page=1&pageSize=10", ct);
        Assert.Equal(id, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        using HttpResponseMessage toggle = await client.PostAsync($"{Blacklist}/{id:D}/toggle", null, ct);
        Assert.Equal(HttpStatusCode.NoContent, toggle.StatusCode);
        Assert.False(Assert.IsType<bool>(await fixture.ScalarAsync("SELECT IsActive FROM [marketingintel].[BlacklistEntries] WHERE Id = @id", id, ct)));
        using HttpResponseMessage deleted = await client.DeleteAsync($"{Blacklist}/{id:D}", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries] WHERE Id = @id", id, ct));

        var subscription = new { name = "fixture", destination = WebhookTarget, secret = "fixture-only", eventsJson = "[\"fixture-event\"]" };
        // SalesAi used this exact legacy URL without the required page value.
        // Even a permitted caller receives 400, which the legacy gate treated as false.
        client.DefaultRequestHeaders.Add("X-Mi-Test-Permission", "marketing-intel-read");
        using HttpResponseMessage legacy = await client.GetAsync("/v1/marketing-intel/consents?take=200", ct);
        Assert.Equal(HttpStatusCode.BadRequest, legacy.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Mi-Test-Permission");
        using HttpResponseMessage forbidden = await client.PostAsJsonAsync("/v1/marketing-intel/webhooks", subscription, ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        client.DefaultRequestHeaders.Add("X-Mi-Test-Permission", ManageWebhooks);
        await PostIdAsync(client, "/v1/marketing-intel/webhooks", subscription, ct);
        var payload = new { name = "fixture-event", eventKey = "fixture-stable-key" };
        Guid first = await PostIdAsync(client, Events, payload, ct);
        Guid replay = await PostIdAsync(client, Events, payload, ct);
        Assert.Equal(first, replay);
        Assert.Equal(1, webhook.Deliveries);
        Assert.Equal(first, await fixture.ScalarAsync("SELECT Id FROM [marketingintel].[CustomerEvents] WHERE EventKey = N'fixture-stable-key'", null, ct));
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    public async Task Migration_upgrade_rollback_and_concurrent_scopes_preserve_business_rows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook);
        await using AsyncServiceScope first = app.Services.CreateAsyncScope();
        await using AsyncServiceScope second = app.Services.CreateAsyncScope();
        var left = BlacklistEntry.Create(null, "left@marketingintel.invalid", "left", DateTime.UtcNow);
        var right = BlacklistEntry.Create(null, "right@marketingintel.invalid", "right", DateTime.UtcNow);

        await Task.WhenAll(CommitAsync(first.ServiceProvider, left, ct), CommitAsync(second.ServiceProvider, right, ct));
        Assert.Equal(2, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries]", null, ct));

        await using AsyncServiceScope failed = app.Services.CreateAsyncScope();
        var rollback = BlacklistEntry.Create(null, "rollback@marketingintel.invalid", "rollback", DateTime.UtcNow);
        IUnitOfWork unitOfWork = failed.ServiceProvider.GetRequiredService<IUnitOfWork>();
        ITransactionExecutor<IUnitOfWork> execution = failed.ServiceProvider.GetRequiredService<ITransactionExecutor<IUnitOfWork>>();
        Result rejected = await execution.ExecuteAsync(unitOfWork, token =>
        {
            failed.ServiceProvider.GetRequiredService<IBlacklistEntryCommandRepository>().Add(rollback);
            return Task.FromResult(Result.Failure(Error.Failure("Fixture.Rollback", "Synthetic staged rollback.")));
        }, TransactionIsolation.ReadCommitted, ct);
        Assert.True(rejected.IsFailure);
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries] WHERE Id = @id", rollback.Id, ct));

        await using MarketingIntelDbContext context = fixture.CreateContext();
        Assert.False(context.Database.HasPendingModelChanges());
        await fixture.SeedRollbackEvidenceAsync(ct);
        SqlException guarded = await Assert.ThrowsAsync<SqlException>(() => fixture.RunScriptAsync(Current + "_rollback.sql", ct));
        Assert.Equal(51000, guarded.Number);
        Assert.Equal(1, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[InboxMessages]", null, ct));
        await fixture.RemoveRollbackEvidenceAsync(ct);
        await fixture.RunScriptAsync(Current + "_rollback.sql", ct);
        Assert.Equal(new[] { Previous }, await context.Database.GetAppliedMigrationsAsync(ct));
        Assert.Equal(2, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries]", null, ct));
        await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
        Assert.Equal(new[] { Previous, Current }, await context.Database.GetAppliedMigrationsAsync(ct));
        Assert.Equal(2, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries]", null, ct));
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    public async Task Public_api_authorization_replay_and_segment_reads_use_real_module_storage()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook);
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IMarketingEventIntakeApi events = services.GetRequiredService<IMarketingEventIntakeApi>();
        IMarketingSegmentAudienceApi audience = services.GetRequiredService<IMarketingSegmentAudienceApi>();
        var request = new ServerCustomerEvent("public-api-event", null, null, "{}", "public-api-key");
        Assert.True((await events.TrackServerEventAsync(request, ct)).IsFailure);
        Assert.True((await audience.GetSegmentUserIdsAsync(Guid.NewGuid(), ct)).IsFailure);
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[CustomerEvents]", null, ct));

        IHttpContextAccessor accessor = services.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "fixture")], "Fixture")) };
        try
        {
            Result<Guid> first = await events.TrackServerEventAsync(request, ct);
            Assert.True(first.IsSuccess);
            Result<Guid> replay = await events.TrackServerEventAsync(request with { PayloadJson = "{\"different\":true}" }, ct);
            Assert.Equal(first.Value, replay.Value);
            Assert.Equal(1, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[CustomerEvents]", null, ct));
            Assert.Equal("{}", await fixture.ScalarAsync("SELECT PayloadJson FROM [marketingintel].[CustomerEvents] WHERE Id = @id", first.Value, ct));
            Assert.Equal(0, webhook.Deliveries);

            var userId = Guid.NewGuid();
            SegmentDefinition segment = SegmentDefinition.Create("fixture-segment", "{}", DateTime.UtcNow).Value;
            SegmentMembership member = SegmentMembership.Add(segment.Id, userId, DateTime.UtcNow).Value;
            services.GetRequiredService<ISegmentDefinitionCommandRepository>().Add(segment);
            services.GetRequiredService<ISegmentMembershipCommandRepository>().Add(member);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            Result<IReadOnlyList<Guid>> members = await audience.GetSegmentUserIdsAsync(segment.Id, ct);
            Assert.True(members.IsSuccess);
            Assert.Equal(userId, Assert.Single(members.Value));
            SqlException denied = await Assert.ThrowsAsync<SqlException>(() => fixture.TryReadPrincipalWriteAsync(ct));
            Assert.Equal(229, denied.Number);
            Assert.Equal(1, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[SegmentMemberships]", null, ct));
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    [Theory(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_read_repository_method_executes_on_the_real_read_only_principal(bool filtered)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook);
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        Type[] ports = [.. System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application").GetTypes().Where(type => type.IsInterface && typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(21, ports.Length);
        int executed = 0;
        foreach (Type port in ports)
        {
            object repository = scope.ServiceProvider.GetRequiredService(port);
            foreach (MethodInfo method in port.GetMethods())
            {
                object?[] parameters = [.. method.GetParameters().Select(parameter => QueryArgument(parameter, filtered, ct))];
                Task operation = Assert.IsAssignableFrom<Task>(method.Invoke(repository, parameters));
                await operation;
                executed++;
            }
        }
        Assert.Equal(50, executed);
    }

    private static object? QueryArgument(ParameterInfo parameter, bool filtered, CancellationToken ct)
    {
        Type type = parameter.ParameterType;
        Guid id = new("b8d61dc7-c335-4f96-bb90-03082f5bc72c");
        if (type == typeof(CancellationToken))
        {
            return ct;
        }
        if (type == typeof(Guid))
        {
            return id;
        }
        if (type == typeof(Guid?))
        {
            return filtered ? id : null;
        }
        if (type == typeof(DateTime?))
        {
            return filtered ? new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc) : null;
        }
        if (type == typeof(Guid[]))
        {
            return filtered ? new[] { id } : Array.Empty<Guid>();
        }
        if (type == typeof(string[]))
        {
            return filtered ? new[] { "fixture" } : Array.Empty<string>();
        }
        if (type == typeof(bool))
        {
            return filtered;
        }
        if (type == typeof(int))
        {
            return parameter.Name == "page" ? 1 : 10;
        }
        if (type == typeof(string))
        {
            return filtered || parameter.Name == "destination" ? "fixture" : null;
        }
        if (type.IsEnum)
        {
            return Enum.ToObject(type, 1);
        }
        throw new InvalidOperationException($"No fixture argument for {parameter.Name} of {type.Name}.");
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    public async Task All_twenty_generic_command_repositories_persist_reload_and_clean_up_real_entities()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook);
        DateTime now = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = Guid.NewGuid();
        var customer = Guid.NewGuid();
        SegmentDefinition segment = SegmentDefinition.Create("segment", "{}", now).Value;
        IntelCampaign campaign = IntelCampaign.Create("campaign", null, IntelChannel.Sms, segment.Id, 0, 0, 2, 72, "fixture", "fixture", null, null, user, now).Value;
        var assignment = CampaignAssignment.Create(campaign.Id, user, AssignmentVariant.Treatment, ContentVariant.A, now, customer);
        var execution = CampaignExecution.Pending(campaign.Id, user, now, customer, assignment.Id);
        JourneyDefinition journey = JourneyDefinition.Create("journey", "{}", now).Value;

        await ExerciseAsync<IntelAuditLog, IIntelAuditLogCommandRepository>(app, IntelAuditLog.Record(user, "fixture", "subject", now), null, null, ct);
        await ExerciseAsync<BlacklistEntry, IBlacklistEntryCommandRepository>(app, BlacklistEntry.Create(user, "fixture", "reason", now), item => item.Toggle(), item => Assert.False(item.IsActive), ct);
        await ExerciseAsync<IntelCampaign, IIntelCampaignCommandRepository>(app, campaign, item => Assert.True(item.Submit(now.AddMinutes(1)).IsSuccess), item => Assert.NotEqual(CampaignStatus.Draft, item.Status), ct);
        await ExerciseAsync<CampaignAssignment, ICampaignAssignmentCommandRepository>(app, assignment, null, null, ct);
        await ExerciseAsync<CampaignExecution, ICampaignExecutionCommandRepository>(app, execution, item => Assert.True(item.Mark(ExecutionStatus.Sent, now.AddMinutes(1)).IsSuccess), item => Assert.Equal(ExecutionStatus.Sent, item.Status), ct);
        await ExerciseAsync<ContentDraft, IContentDraftCommandRepository>(app, ContentDraft.Create(campaign.Id, "draft", "fixture", now).Value, item => Assert.True(item.Update(campaign.Id, "updated", "fixture").IsSuccess), item => Assert.Equal("updated", item.Title), ct);
        await ExerciseAsync<ChannelDeliveryLog, IChannelDeliveryLogCommandRepository>(app, ChannelDeliveryLog.Queue(user, IntelChannel.Sms, campaign.Id, execution.Id, now), item => item.ApplyCallback(DeliveryStatus.Delivered, "fixture", "external", null, now.AddMinutes(1)), item => Assert.Equal(DeliveryStatus.Delivered, item.Status), ct);
        await ExerciseAsync<ConsentRecord, IConsentRecordCommandRepository>(app, ConsentRecord.Record(user, "fixture", IntelChannel.Sms, ConsentDecision.Granted, now), item => item.ApplyDecision(ConsentDecision.Denied, now.AddMinutes(1)), item => Assert.Equal(ConsentDecision.Denied, item.Decision), ct);
        await ExerciseAsync<CustomerEvent, ICustomerEventCommandRepository>(app, CustomerEvent.Track("fixture", customer, user, "{}", now, "repository-test"), null, null, ct);
        await ExerciseAsync<ExperimentDefinition, IExperimentDefinitionCommandRepository>(app, ExperimentDefinition.Create("experiment", "fixture", now).Value, item => Assert.True(item.Update("updated", "fixture").IsSuccess), item => Assert.Equal("updated", item.Name), ct);
        await ExerciseAsync<CustomerFeatureSnapshot, ICustomerFeatureSnapshotCommandRepository>(app, CustomerFeatureSnapshot.Capture(customer, "v1", "{}", now).Value, item => Assert.True(item.Update("v2", "{}", customer).IsSuccess), item => Assert.Equal("v2", item.Version), ct);
        await ExerciseAsync<JourneyDefinition, IJourneyDefinitionCommandRepository>(app, journey, item => Assert.True(item.Update("updated", "{}", false).IsSuccess), item => Assert.False(item.IsActive), ct);
        await ExerciseAsync<JourneyRun, IJourneyRunCommandRepository>(app, JourneyRun.Start(journey.Id, user, now, customer).Value, item => Assert.True(item.Advance("next", now.AddMinutes(1)).IsSuccess), item => Assert.Equal("next", item.Step), ct);
        await ExerciseAsync<KillSwitch, IKillSwitchCommandRepository>(app, KillSwitch.Create(KillScope.Sms, false, now), item => item.Set(true, now.AddMinutes(1)), item => Assert.True(item.IsBlocked), ct);
        await ExerciseAsync<ModelRegistry, IModelRegistryCommandRepository>(app, ModelRegistry.Register("model", "v1", "{}", "{}", user, null, now).Value, item => Assert.True(item.Update("model", "v2", "{}", "{}", user, null).IsSuccess), item => Assert.Equal("v2", item.Version), ct);
        await ExerciseAsync<CustomerRfm, ICustomerRfmCommandRepository>(app, CustomerRfm.Create(customer, user, 1, 2, 3, 1, 1, 1, "fixture", now), null, null, ct);
        await ExerciseAsync<CustomerScore, ICustomerScoreCommandRepository>(app, CustomerScore.Record(user, "fixture", 0.1m, now, customer).Value, item => item.Replace(0.2m, now.AddMinutes(1), customer), item => Assert.Equal(0.2m, item.Value), ct);
        await ExerciseAsync<SegmentDefinition, ISegmentDefinitionCommandRepository>(app, segment, item => Assert.True(item.Update("updated", "{}", now.AddMinutes(1)).IsSuccess), item => Assert.Equal("updated", item.Name), ct);
        await ExerciseAsync<SegmentMembership, ISegmentMembershipCommandRepository>(app, SegmentMembership.Add(segment.Id, user, now, customer).Value, item => Assert.True(item.Update(segment.Id, user, customer, "updated", now, null).IsSuccess), item => Assert.Equal("updated", item.Reason), ct);
        await ExerciseAsync<OutboundWebhook, IOutboundWebhookCommandRepository>(app, OutboundWebhook.Create("fixture", WebhookTarget, "fixture-only", "[]", now).Value, item => item.Toggle(), item => Assert.False(item.IsActive), ct);
    }

    private static async Task ExerciseAsync<TEntity, TRepository>(WebApplication app, TEntity entity, Action<TEntity>? mutate, Action<TEntity>? verify, CancellationToken ct)
        where TEntity : Entity<Guid>
        where TRepository : class, IGenericCommandRepository<TEntity, Guid>
    {
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TRepository>().Add(entity);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            TEntity? loaded = await scope.ServiceProvider.GetRequiredService<TRepository>().GetByIdAsync(entity.Id, ct);
            Assert.NotNull(loaded);
            if (mutate is not null)
            {
                mutate(loaded);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
        }
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            TRepository repository = scope.ServiceProvider.GetRequiredService<TRepository>();
            TEntity? loaded = await repository.GetByIdAsync(entity.Id, ct);
            Assert.NotNull(loaded);
            verify?.Invoke(loaded);
            repository.Delete(loaded);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<TRepository>().GetByIdAsync(entity.Id, ct));
        }
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set MARKETINGINTEL_TEST_SQL to a disposable loopback SQL Server master connection.")]
    public async Task Ordering_public_api_and_marketing_stats_adapter_preserve_permissions_and_real_projection()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using var webhook = new WebhookFixture(fixture);
        await using WebApplication app = BuildApp(fixture, webhook, includeOrdering: true);
        var user = Guid.NewGuid();
        var customer = Guid.NewGuid();
        DateTime now = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        Order order = Order.Create(user, customer, now).Value;
        Cart cart = Cart.Create(user, customer, null, now).Value;
        await using (AsyncServiceScope setup = app.Services.CreateAsyncScope())
        {
            await setup.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.MigrateAsync(ct);
            await fixture.GrantOrderingReadsAsync(ct);
            setup.ServiceProvider.GetRequiredService<IOrderCommandRepository>().Add(order);
            setup.ServiceProvider.GetRequiredService<ICartCommandRepository>().Add(cart);
            await setup.ServiceProvider.GetRequiredService<Modules.Ordering.Application.Abstractions.Data.IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IOrderingIntelligenceApi api = services.GetRequiredService<IOrderingIntelligenceApi>();
        IOrderStatsClient stats = services.GetRequiredService<IOrderStatsClient>();
        IHttpContextAccessor accessor = services.GetRequiredService<IHttpContextAccessor>();
        Assert.True((await api.ListOrdersAsync(customer, ct)).IsFailure);
        Assert.Empty(await stats.ListAsync(30, ct));
        var context = new DefaultHttpContext();
        accessor.HttpContext = context;
        try
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "fixture")], "Fixture"));
            context.Request.Headers.Authorization = "Bearer fixture";
            Assert.True((await api.GetOrderAsync(order.Id, ct)).IsFailure);
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "fixture"), new Claim("permission", "orders-read")], "Fixture"));
            Assert.Equal(order.Id, Assert.Single((await api.ListOrdersAsync(customer, ct)).Value).Id);
            Assert.Equal(order.Id, (await api.GetOrderAsync(order.Id, ct)).Value.Id);
            Assert.Equal(order.Id, (await api.GetOrderEconomicsAsync(order.Id, ct)).Value.OrderId);
            Assert.Equal(cart.Id, Assert.Single((await api.ListCartsAsync(customer, ct)).Value).Id);
            Assert.Equal(customer, Assert.Single((await api.ListStatsAsync(30, ct)).Value).CustomerId);
            Assert.Equal(1, Assert.Single((await api.CountOrdersAsync([customer], 30, ct)).Value).Count);
            Assert.Equal(customer, Assert.Single(await stats.ListAsync(30, ct)).CustomerId);
            Assert.Equal(1, Assert.Single(await stats.CountAsync([customer], 30, ct)).Count);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    private static async Task CommitAsync(IServiceProvider services, BlacklistEntry entity, CancellationToken ct)
    {
        services.GetRequiredService<IBlacklistEntryCommandRepository>().Add(entity);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
    }

    private static async Task<Guid> PostIdAsync(HttpClient client, string url, object payload, CancellationToken ct)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(url, payload, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
    }

    private static WebApplication BuildApp(SqlFixture fixture, WebhookFixture webhook, bool includeOrdering = false)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReadDatabase"] = fixture.ReadConnection,
            ["ConnectionStrings:WriteDatabase"] = fixture.WriteConnection
        });
        builder.Services.AddApplication(includeOrdering ? [System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application"), System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Application")] : [System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application")]);
        if (includeOrdering)
        {
            builder.Services.AddOrderingModule(builder.Configuration);
        }
        builder.Services.AddMarketingIntelModule(builder.Configuration);
        builder.Services.AddSingleton<IDateTimeProvider, FixtureClock>();
        builder.Services.AddSingleton<IIdentityUserDirectoryApi, FixtureIdentity>();
        builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>("Fixture", null);
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(ManageWebhooks, policy => policy.RequireClaim("permission", ManageWebhooks));
            options.AddPolicy("marketing-intel-read", policy => policy.RequireClaim("permission", "marketing-intel-read"));
        });
        builder.Services.AddHttpClient("MarketingIntel.Webhooks").ConfigurePrimaryHttpMessageHandler(() => webhook);
        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        return app;
    }

    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FixtureIdentity : IIdentityUserDirectoryApi;

    private sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.ContainsKey("X-Mi-Test-User"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "fixture")], Scheme.Name);
            if (Request.Headers.TryGetValue("X-Mi-Test-Permission", out Microsoft.Extensions.Primitives.StringValues permission))
            {
                identity.AddClaim(new Claim("permission", permission.ToString()));
            }

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class WebhookFixture(SqlFixture fixture) : HttpMessageHandler
    {
        public int Deliveries { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(WebhookTarget, request.RequestUri?.AbsoluteUri);
            Assert.Equal("fixture-event", Assert.Single(request.Headers.GetValues("X-OrderPro-Event")));
            Assert.NotEmpty(Assert.Single(request.Headers.GetValues("X-OrderPro-Signature")));
            Assert.Equal(1, await fixture.ScalarAsync("SELECT COUNT(*) FROM [marketingintel].[CustomerEvents] WHERE EventKey = N'fixture-stable-key'", null, cancellationToken));
            Deliveries++;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private sealed class SqlFixture(string masterConnection) : IAsyncDisposable
    {
        private readonly string _database = "MarketingIntelTest_" + Guid.NewGuid().ToString("N");
        private readonly string _readLogin = "MarketingIntelReader_" + Guid.NewGuid().ToString("N");
        private readonly string _readPassword = "MiFixtureAa!" + Guid.NewGuid().ToString("N");

        public string WriteConnection => new SqlConnectionStringBuilder(masterConnection) { InitialCatalog = _database }.ConnectionString;
        public string ReadConnection => new SqlConnectionStringBuilder(WriteConnection) { UserID = _readLogin, Password = _readPassword }.ConnectionString;

        [SuppressMessage("Reliability", "CA2000", Justification = "The guarded finally disposes a failed fixture; successful construction transfers ownership to the await using caller.")]
        public static async Task<SqlFixture> CreateAsync(CancellationToken ct)
        {
            var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MARKETINGINTEL_TEST_SQL")) { Pooling = false };
            Assert.Equal("master", settings.InitialCatalog);
            Assert.Matches("^127[.]0[.]0[.]1,[0-9]+$", settings.DataSource);
            SqlFixture? fixture = null;
            try
            {
                fixture = new(settings.ConnectionString);
                await using MarketingIntelDbContext context = fixture.CreateContext();
                await context.GetService<IMigrator>().MigrateAsync(Previous, ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await ExecuteAsync(settings.ConnectionString, $"CREATE LOGIN [{fixture._readLogin}] WITH PASSWORD = '{fixture._readPassword}'", ct);
                await ExecuteAsync(fixture.WriteConnection,
                    $"CREATE USER [{fixture._readLogin}] FOR LOGIN [{fixture._readLogin}]; GRANT SELECT ON SCHEMA::[marketingintel] TO [{fixture._readLogin}];", ct);
                SqlFixture ready = fixture;
                fixture = null;
                return ready;
            }
            finally
            {
                if (fixture is not null)
                {
                    await fixture.DisposeAsync();
                }
            }
        }

        public Task GrantOrderingReadsAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            $"GRANT SELECT ON SCHEMA::[ordering] TO [{_readLogin}];", ct);

        public Task TryReadPrincipalWriteAsync(CancellationToken ct) => ExecuteAsync(ReadConnection,
            "UPDATE [marketingintel].[SegmentMemberships] SET Reason = N'forbidden';", ct);

        public Task SeedRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "INSERT INTO [marketingintel].[InboxMessages] (Id, Type, Content) VALUES (NEWID(), N'fixture', N'{}');", ct);

        public Task RemoveRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "DELETE FROM [marketingintel].[InboxMessages] WHERE Type = N'fixture';", ct);

        public MarketingIntelDbContext CreateContext() => new(new DbContextOptionsBuilder<MarketingIntelDbContext>()
            .UseSqlServer(WriteConnection, options => options.MigrationsHistoryTable("__EFMigrationsHistory", "marketingintel")).Options);

        [SuppressMessage("Security", "CA2100", Justification = "All fixture statements are fixed source literals. The optional row identifier is bound as a parameter.")]
        public async Task<object?> ScalarAsync(string sql, Guid? id, CancellationToken ct)
        {
            await using var connection = new SqlConnection(ReadConnection);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("@id", id.Value);
            }
            return await command.ExecuteScalarAsync(ct);
        }

        [SuppressMessage("Security", "CA2100", Justification = "Statements are checked-in migration scripts executed only on a named disposable fixture database.")]
        public async Task RunScriptAsync(string name, CancellationToken ct)
        {
            DirectoryInfo? root = new(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
            {
                root = root.Parent;
            }
            Assert.NotNull(root);
            string script = await File.ReadAllTextAsync(Path.Combine(root.FullName, "scripts", "migrations", "MarketingIntel", name), ct);
            await using var connection = new SqlConnection(WriteConnection);
            await connection.OpenAsync(ct);
            foreach (string batch in Regex.Split(script, "^GO\\s*$", RegexOptions.Multiline, TimeSpan.FromSeconds(1)))
            {
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }
                await using SqlCommand command = connection.CreateCommand();
                command.CommandText = batch;
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        public async ValueTask DisposeAsync() => await ExecuteAsync(masterConnection,
            $"IF DB_ID(N'{_database}') IS NOT NULL BEGIN ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]; END; " +
            $"IF SUSER_ID(N'{_readLogin}') IS NOT NULL DROP LOGIN [{_readLogin}];", CancellationToken.None);

        [SuppressMessage("Security", "CA2100", Justification = "Fixture DDL uses only generated identifiers and a generated disposable login password.")]
        private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken ct)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(ct);
        }
    }
}
