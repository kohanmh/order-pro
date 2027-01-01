using OrderPro.Modules.Engagement.Application.Export.Queries;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Application.Promotions.Queries;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Banners.Queries;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries;
using OrderPro.Modules.Engagement.Application.Notifications.Queries;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.PushCampaignRecipients;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class EngagementTypedReadSqlTests
{
    [Fact]
    public async Task Banner_campaign_and_notification_use_typed_read_principal_and_owned_command_repository()
    {
        string? source = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(source), "Requires isolated SQL Server.");
        var writer = new SqlConnectionStringBuilder(source) { InitialCatalog = $"OrderPro_Engagement_Read_{Guid.NewGuid():N}", Pooling = false };
        Assert.StartsWith("127.0.0.1,", writer.DataSource, StringComparison.Ordinal);
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using EngagementSqlReadPrincipal principal = new(source, writer.InitialCatalog);
        await principal.CreateAsync(ct);
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = writer.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
        };
        await using ServiceProvider provider = new ServiceCollection().AddLogging().AddEngagementModule(configuration).BuildServiceProvider();
        var customer = Guid.NewGuid();
        var category = Guid.NewGuid();
        var actor = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        Banner banner = Banner.Create("Fixture banner", "fixture/banner.jpg", "/product", 1, null, null, now, [customer], [category]).Value;
        PushCampaign campaign = PushCampaign.Create(actor, "Fixture campaign", "Fixture message", CampaignAudienceKind.All, "/product", null, now).Value;
        PushCampaignRecipient recipient = PushCampaignRecipient.Create(campaign.Id, actor, "fixture-recipient", now).Value;
        Assert.True(recipient.Claim("fixture-owner", now, TimeSpan.FromMinutes(1)).IsSuccess);
        Assert.True(recipient.MarkSent("fixture-owner").IsSuccess);

        Discount discount = Discount.Create("Fixture discount", "FIX-DISC", DiscountCategory.Product,
            PromotionValueKind.Percent, 5, 0, 0, 0, false, false, 1, 0, null, null, now).Value;
        Promotion promotion = Promotion.Create("FIX-PROMO", PromotionValueKind.Percent, 5, 0, 0, 0, now.AddDays(-1), now.AddDays(1)).Value;
        var orderId = Guid.NewGuid();
        DiscountUsage usage = DiscountUsage.RecordDiscount(discount.Id, orderId, customer, 5, "Fixture usage", actor, now).Value;
        OrderItemDiscount line = OrderItemDiscount.AllocateDiscount(Guid.NewGuid(), orderId, discount.Id, usage.Id, 5, now).Value;
        DateTime expiry = now.AddMinutes(-10);
        DiscountReservation[] stale = [.. Enumerable.Range(0, 3).Select(index => DiscountReservation.Create(
            Guid.NewGuid(), customer, $"fixture-stale-{index}", new string('a', 64), "{}", 100, 0, 100,
            expiry, expiry.AddMinutes(-10)).Value)];
        DiscountReservation committed = DiscountReservation.Create(Guid.NewGuid(), customer, "fixture-commit",
            new string('b', 64), "{}", 100, 0, 100, now.AddMinutes(10), now).Value;
        string commitKey = $"order:{committed.OrderId:N}:discount-commit";
        Assert.True(committed.Transition(true, commitKey, now).IsSuccess);

        try
        {
            await using (AsyncServiceScope setup = provider.CreateAsyncScope())
            {
                IServiceProvider services = setup.ServiceProvider;
                EngagementDbContext context = services.GetRequiredService<EngagementDbContext>();
                await context.Database.MigrateAsync(ct);
                await principal.GrantAsync(ct);
                services.GetRequiredService<IBannerCommandRepository>().Add(banner);
                services.GetRequiredService<IPushCampaignCommandRepository>().Add(campaign);
                context.Set<PushCampaignRecipient>().Add(recipient);
                services.GetRequiredService<IDiscountCommandRepository>().Add(discount);
                services.GetRequiredService<IPromotionCommandRepository>().Add(promotion);
                IDiscountUsageCommandRepository ledger = services.GetRequiredService<IDiscountUsageCommandRepository>();
                ledger.Add(usage);
                ledger.Add(line);
                IDiscountReservationCommandRepository reservations = services.GetRequiredService<IDiscountReservationCommandRepository>();
                foreach (DiscountReservation reservation in stale)
                {
                    reservations.Add(reservation);
                }
                reservations.Add(committed);
                await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }

            await using (AsyncServiceScope read = provider.CreateAsyncScope())
            {
                IServiceProvider services = read.ServiceProvider;
                IBannerQueryRepository banners = services.GetRequiredService<IBannerQueryRepository>();
                (OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners.BannerAdminRow? Header, IReadOnlyList<Guid> CustomerIds, IReadOnlyList<Guid> CategoryIds) detail = await banners.GetDetailAsync(banner.Id, ct);
                Assert.Equal(banner.Id, detail.Header!.Id);
                Assert.Equal(customer, Assert.Single(detail.CustomerIds));
                Assert.Equal(category, Assert.Single(detail.CategoryIds));
                Assert.Equal(banner.Id, Assert.Single((await banners.GetPageAsync("Fixture banner", 1, 10, null, null, null, ct)).Items).Id);
                Assert.Equal(banner.Id, Assert.Single(await banners.GetHomepageAsync(customer, [], null, now, ct)).Id);
                Assert.Empty(await banners.GetHomepageAsync(Guid.NewGuid(), [], null, now, ct));
                Assert.Equal("fixture/banner.jpg", await banners.GetMediaAsync(banner.Id, now, ct));

                IPushCampaignQueryRepository campaigns = services.GetRequiredService<IPushCampaignQueryRepository>();
                Assert.Equal(campaign.Id, (await campaigns.GetDetailAsync(campaign.Id, ct))!.Id);
                Assert.Equal(campaign.Id, Assert.Single((await campaigns.GetPageAsync("Fixture campaign", 1, 10, null, null, null, ct)).Items).Id);
                Assert.Equal(campaign.Id, (await campaigns.GetAudienceAsync(campaign.Id, ct))!.Id);
                INotificationInboxQueryRepository notifications = services.GetRequiredService<INotificationInboxQueryRepository>();
                Assert.NotNull(await notifications.GetAsync(campaign.Id, actor, ct));
                Assert.Null(await notifications.GetAsync(campaign.Id, Guid.NewGuid(), ct));

                IDiscountAdminQueryRepository discounts = services.GetRequiredService<IDiscountAdminQueryRepository>();
                Assert.Equal(discount.Id, (await discounts.GetDetailAsync(discount.Id, null, ct)).Header!.Id);
                Assert.Equal(discount.Id, Assert.Single((await discounts.GetPageAsync("FIX-DISC", null, null, null, null, null, 1, 10, ct)).Items).Id);
                IPromotionAdminQueryRepository promotions = services.GetRequiredService<IPromotionAdminQueryRepository>();
                Assert.Equal(promotion.Id, (await promotions.GetDetailAsync(promotion.Id, ct))!.Id);
                Assert.Equal(promotion.Id, Assert.Single((await promotions.GetPageAsync("FIX-PROMO", 1, 10, ct)).Items).Id);
                IDiscountLedgerQueryRepository ledger = services.GetRequiredService<IDiscountLedgerQueryRepository>();
                Assert.Equal(usage.Id, (await ledger.GetUsageAsync(usage.Id, ct))!.Id);
                Assert.Equal(usage.Id, Assert.Single((await ledger.GetUsagePageAsync(null, [], 1, 10, null, null, ct)).Items).Id);
                Assert.Equal(line.Id, (await ledger.GetLineAsync(line.Id, ct))!.Id);
                Assert.Equal(line.Id, Assert.Single((await ledger.GetLinePageAsync("FIX-DISC", 1, 10, null, null, ct)).Items).Id);

                IDiscountReservationQueryRepository reservations = services.GetRequiredService<IDiscountReservationQueryRepository>();
                IReadOnlyList<EngagementStaleReservation> firstPage = await reservations.ListStaleAsync(now, 1, null, null, ct);
                EngagementStaleReservation cursor = Assert.Single(firstPage);
                IReadOnlyList<EngagementStaleReservation> following = await reservations.ListStaleAsync(now, 100, cursor.ExpiresAtUtc, cursor.ReservationId, ct);
                Assert.Equal(2, following.Count);
                Assert.DoesNotContain(following, value => value.ReservationId == cursor.ReservationId);
                Assert.Equal(DiscountReservationState.Committed, (await reservations.GetSnapshotAsync(committed.Id, ct))!.State);
                Assert.True(await reservations.IsCommittedAsync(committed.Id, committed.OrderId, commitKey, ct));
                Assert.False(await reservations.IsCommittedAsync(committed.Id, Guid.NewGuid(), commitKey, ct));

                IEngagementExportQueryRepository exports = services.GetRequiredService<IEngagementExportQueryRepository>();
                Assert.Equal("FIX-DISC", Assert.Single(await exports.GetDiscountsAsync(true, ct)).Code);
                Assert.Equal("Fixture banner", Assert.Single(await exports.GetBannersAsync(true, ct)).Title);

                await using SqlConnection observer = new(principal.ConnectionString);
                SqlException denied = await Assert.ThrowsAsync<SqlException>(() => observer.ExecuteAsync(
                    new CommandDefinition("UPDATE [engagement].Banners SET Title=N'forbidden' WHERE Id=@Id;", new { banner.Id }, cancellationToken: ct)));
                Assert.Equal(229, denied.Number);
            }

            await using (AsyncServiceScope update = provider.CreateAsyncScope())
            {
                IBannerCommandRepository banners = update.ServiceProvider.GetRequiredService<IBannerCommandRepository>();
                Banner existing = (await banners.GetByIdAsync(banner.Id, ct))!;
                Assert.True(existing.Configure("Fixture updated", "fixture/banner.jpg", "/product", 1, null, null, true, now).IsSuccess);
                await update.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }

            await using (AsyncServiceScope delete = provider.CreateAsyncScope())
            {
                IBannerQueryRepository read = delete.ServiceProvider.GetRequiredService<IBannerQueryRepository>();
                Assert.Equal("Fixture updated", (await read.GetDetailAsync(banner.Id, ct)).Header!.Title);
                IBannerCommandRepository banners = delete.ServiceProvider.GetRequiredService<IBannerCommandRepository>();
                banners.Delete((await banners.GetByIdAsync(banner.Id, ct))!);
                await delete.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }

            await using AsyncServiceScope verify = provider.CreateAsyncScope();
            Assert.Null((await verify.ServiceProvider.GetRequiredService<IBannerQueryRepository>().GetDetailAsync(banner.Id, ct)).Header);
        }
        finally
        {
            await using AsyncServiceScope cleanup = provider.CreateAsyncScope();
            await cleanup.ServiceProvider.GetRequiredService<EngagementDbContext>().Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
