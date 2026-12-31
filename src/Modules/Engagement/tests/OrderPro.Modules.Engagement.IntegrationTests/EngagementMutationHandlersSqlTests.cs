using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;
using OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;
using OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.UpdatePushCampaign;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ArchiveDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.UpdateDiscount;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class EngagementMutationHandlersSqlTests
{
    [Fact]
    public async Task Banner_campaign_discount_and_attribution_handlers_commit_and_replay_real_SQL()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(server) { InitialCatalog = $"OrderPro_Engagement_Handlers_{Guid.NewGuid():N}" };
        await using var principal = new EngagementSqlReadPrincipal(server, connection.InitialCatalog);
        await principal.CreateAsync(ct);
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
        };
        var notification = new PushSink();
        IServiceCollection services = new ServiceCollection().AddLogging().AddEngagementModule(config);
        services.AddSingleton<IStorageProvider, GetAdminDiscountQueryHandlerSqlTests.StubStorageProvider>();
        services.AddSingleton<ICustomersClient, GetAdminDiscountQueryHandlerSqlTests.StubCustomersClient>();
        services.AddSingleton<ICatalogProductDirectoryApi, CatalogBoundary>();
        services.AddSingleton<IMarketingIntelAudience, NoSegment>();
        services.AddSingleton<INotificationClient>(notification);
        services.AddSingleton<IOrderingClient, OrderBoundary>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope setup = provider.CreateAsyncScope();
        EngagementDbContext db = setup.ServiceProvider.GetRequiredService<EngagementDbContext>();
        DateTime now = DateTime.UtcNow;

        try
        {
            await db.Database.MigrateAsync(ct);
            await principal.GrantAsync(ct);
            var bannerCreate = new CreateBannerCommand("Fixture banner", "banner/fixture.jpg", "", 1, null, null, "banner-create");
            Result<Guid> banner = await RunAsync<CreateBannerCommandHandler, Result<Guid>>(handler => handler.Handle(bannerCreate, ct));
            Assert.True(banner.IsSuccess, banner.Error.Description);
            Assert.Equal(banner.Value, (await RunAsync<CreateBannerCommandHandler, Result<Guid>>(handler => handler.Handle(bannerCreate, ct))).Value);
            string bannerVersion = Convert.ToBase64String((await db.Set<Banner>().AsNoTracking().SingleAsync(row => row.Id == banner.Value, ct)).RowVersion);
            var bannerUpdate = new UpdateBannerCommand(banner.Value, "Updated banner", "banner/fixture.jpg", "", 2, null, null, true, "banner-update", bannerVersion);
            await TwiceAsync<UpdateBannerCommandHandler>(handler => handler.Handle(bannerUpdate, ct));
            bannerVersion = Convert.ToBase64String((await db.Set<Banner>().AsNoTracking().SingleAsync(row => row.Id == banner.Value, ct)).RowVersion);
            var bannerArchive = new ArchiveBannerCommand(banner.Value, bannerVersion, "banner-archive");
            await TwiceAsync<ArchiveBannerCommandHandler>(handler => handler.Handle(bannerArchive, ct));
            Assert.False((await db.Set<Banner>().AsNoTracking().SingleAsync(row => row.Id == banner.Value, ct)).IsActive);

            var actor = Guid.NewGuid();
            var campaignCreate = new CreatePushCampaignCommand(actor, "fixture", "Fixture campaign", "Fixture body", "All", [], [], "/", null,
                "campaign-create", null, true);
            Result<Guid> campaign = await RunAsync<CreatePushCampaignCommandHandler, Result<Guid>>(handler => handler.Handle(campaignCreate, ct));
            Assert.True(campaign.IsSuccess, campaign.Error.Description);
            Assert.Equal(campaign.Value, (await RunAsync<CreatePushCampaignCommandHandler, Result<Guid>>(handler => handler.Handle(campaignCreate, ct))).Value);
            string campaignVersion = Convert.ToBase64String((await db.Set<PushCampaign>().AsNoTracking().SingleAsync(row => row.Id == campaign.Value, ct)).RowVersion);
            var campaignUpdate = new UpdatePushCampaignCommand(campaign.Value, actor, "fixture", "Updated campaign", "Fixture body", "All", [], [], "/", null,
                "campaign-update", campaignVersion, null, true);
            await TwiceAsync<UpdatePushCampaignCommandHandler>(handler => handler.Handle(campaignUpdate, ct));
            campaignVersion = Convert.ToBase64String((await db.Set<PushCampaign>().AsNoTracking().SingleAsync(row => row.Id == campaign.Value, ct)).RowVersion);
            var campaignQueue = new QueuePushCampaignCommand(campaign.Value, "campaign-queue", campaignVersion, "fixture");
            await TwiceAsync<QueuePushCampaignCommandHandler>(handler => handler.Handle(campaignQueue, ct));
            Assert.Equal(1, notification.Calls);

            Guid initialCustomer = Guid.NewGuid(), replacementCustomer = Guid.NewGuid();
            var discountCreate = new CreateDiscountCommand("Fixture discount", "FIXTURE-DISCOUNT", "Cart", "Percent", 5,
                0, 0, 0, false, false, 1, 0, 0, "Piece", null, null, null, true, "discount-create",
                [], [], [initialCustomer], [], [], [], []);
            Result<Guid> discount = await RunAsync<CreateDiscountCommandHandler, Result<Guid>>(handler => handler.Handle(discountCreate, ct));
            Assert.True(discount.IsSuccess, discount.Error.Description);
            Assert.Equal(discount.Value, (await RunAsync<CreateDiscountCommandHandler, Result<Guid>>(handler => handler.Handle(discountCreate, ct))).Value);
            string discountVersion = Convert.ToBase64String((await db.Set<Discount>().AsNoTracking().SingleAsync(row => row.Id == discount.Value, ct)).RowVersion);
            var discountUpdate = new UpdateDiscountCommand(discount.Value, "Updated discount", "FIXTURE-DISCOUNT", "Cart", "Percent", 6,
                0, 0, 0, false, false, 1, 0, 0, "Piece", null, null, null, true, "discount-update", discountVersion,
                [], [], [replacementCustomer], [], [], [], []);
            await TwiceAsync<UpdateDiscountCommandHandler>(handler => handler.Handle(discountUpdate, ct));
            Discount saved = await db.Set<Discount>().Include(row => row.Customers).AsNoTracking().SingleAsync(row => row.Id == discount.Value, ct);
            Assert.Equal(6m, saved.Value);
            Assert.Equal(replacementCustomer, Assert.Single(saved.Customers).CustomerId);
            var deactivate = new ActivationDiscountCommand(discount.Value, false, "discount-activation");
            await TwiceAsync<ActivationDiscountCommandHandler>(handler => handler.Handle(deactivate, ct));
            discountVersion = Convert.ToBase64String((await db.Set<Discount>().AsNoTracking().SingleAsync(row => row.Id == discount.Value, ct)).RowVersion);
            var discountArchive = new ArchiveDiscountCommand(discount.Value, discountVersion, "discount-archive");
            await TwiceAsync<ArchiveDiscountCommandHandler>(handler => handler.Handle(discountArchive, ct));

            DiscountUsage usage = DiscountUsage.RecordDiscount(discount.Value, Guid.NewGuid(), Guid.NewGuid(), 100, "fixture", actor, now).Value;
            setup.ServiceProvider.GetRequiredService<IDiscountUsageCommandRepository>().Add(usage);
            await setup.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            var attribution = new RecordDiscountAttributionCommand(usage.Id, [new(Guid.NewGuid(), 100)], "discount-attribution", "fixture");
            Result<DiscountAttributionResponse> allocated = await RunAsync<RecordDiscountAttributionCommandHandler, Result<DiscountAttributionResponse>>(handler => handler.Handle(attribution, ct));
            Assert.True(allocated.IsSuccess, allocated.Error.Description);
            Assert.False(allocated.Value.Replayed);
            Assert.True((await RunAsync<RecordDiscountAttributionCommandHandler, Result<DiscountAttributionResponse>>(handler => handler.Handle(attribution, ct))).Value.Replayed);

            await using SqlConnection sql = new(connection.ConnectionString);
            Assert.Equal(11, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE CompletedAtUtc IS NOT NULL
                    AND ResultVersion=1 AND ResourceId IS NOT NULL AND Fingerprint LIKE 'v2:%';
                """, cancellationToken: ct)));
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE CompletedAtUtc IS NULL", cancellationToken: ct)));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        async Task<TResult> RunAsync<THandler, TResult>(Func<THandler, Task<TResult>> action) where THandler : class
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await action(ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider));
        }

        async Task TwiceAsync<THandler>(Func<THandler, Task<Result>> action) where THandler : class
        {
            Result first = await RunAsync<THandler, Result>(action);
            Assert.True(first.IsSuccess, first.Error.Description);
            Result second = await RunAsync<THandler, Result>(action);
            Assert.True(second.IsSuccess, second.Error.Description);
        }
    }

    private sealed class CatalogBoundary : ICatalogProductDirectoryApi
    {
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Fixture does not target products.");
    }

    private sealed class NoSegment : IMarketingIntelAudience
    {
        public Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(Guid segmentId, string accessToken, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Broadcast fixture does not use segments.");
    }

    private sealed class PushSink : INotificationClient
    {
        public int Calls { get; private set; }
        public Task<Result<int>> EnqueuePushAsync(bool broadcast, IReadOnlyList<Guid> userIds, string title, string body,
            string? clickPath, string? mediaPath, string correlationId, string idempotencyKey, string accessToken, CancellationToken cancellationToken = default)
        {
            Assert.True(broadcast);
            Assert.Empty(userIds);
            Assert.StartsWith("campaign:", idempotencyKey, StringComparison.Ordinal);
            Calls++;
            return Task.FromResult(Result.Success(1));
        }
    }

    private sealed class OrderBoundary : IOrderingClient
    {
        public Task<Result> EnsureOrderItemsBelongToOrderAsync(Guid orderId, IReadOnlyList<Guid> orderItemIds,
            string accessToken, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());

        public Task<IReadOnlyDictionary<Guid, OrderItemSnapshot>> GetOrderItemsAsync(IReadOnlyList<Guid> orderItemIds,
            string accessToken, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
