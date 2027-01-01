using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Bootstrapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class ComboRulesMigrationTests
{
    [Fact]
    public async Task Legacy_combo_converts_to_volume_tier_and_quotes_through_the_loader()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = $"OrderPro_Engagement_Combo_{Guid.NewGuid():N}"
        };
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer(connection.ConnectionString)
            .Options;
        await using var db = new EngagementDbContext(options);
        await using EngagementSqlReadPrincipal principal = new(server, connection.InitialCatalog);
        await principal.CreateAsync(cancellationToken);
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString, ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString }).Build();
        await using ServiceProvider provider = new ServiceCollection().AddLogging().AddEngagementModule(configuration).BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        IDiscountCommandRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        try
        {
            await db.Database.MigrateAsync("20261229140000_AddDistinctProductBoundsToDiscountTiers", cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @LegacyId uniqueidentifier = NEWID();
                DECLARE @ConfiguredId uniqueidentifier = NEWID();
                INSERT INTO [engagement].[Discounts]
                    (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                     MaximumDiscountAmount, MinimumQuantity, IsExclusive, IsActive,
                     Priority, UsageLimit, UsageCount, ReservedUsageCount, MaximumDiscountedQuantity,
                     DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
                VALUES
                    (@LegacyId, 'Legacy combo', 'LEGACY', 0, 'Combo', 'Percent', 3, 0,
                     0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, {now}),
                    (@ConfiguredId, 'Configured combo', 'NEW-COMBO', 0, 'Combo', 'Percent', 3, 0,
                     0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, {now});
                INSERT INTO [engagement].[DiscountProducts] (Id, DiscountId, ProductId, Quantity)
                VALUES (NEWID(), @LegacyId, {first}, 2), (NEWID(), @LegacyId, {second}, 0),
                       (NEWID(), @ConfiguredId, {first}, 0), (NEWID(), @ConfiguredId, {second}, 0);
                UPDATE [engagement].[Discounts]
                SET ComboRulesJson = {ComboJson(first, second)}
                WHERE Id = @ConfiguredId;
                """, cancellationToken);

            await db.Database.MigrateAsync(cancellationToken);
            await principal.GrantAsync(cancellationToken);

            Discount[] converted = await db.Set<Discount>().Include(discount => discount.Tiers).ThenInclude(tier => tier.Products)
                .OrderBy(discount => discount.Code)
                .ToArrayAsync(cancellationToken);
            Assert.Equal(2, converted.Length);
            Assert.All(converted, discount =>
            {
                Assert.Equal(DiscountCategory.Volume, discount.Category);
                Assert.Null(discount.ComboRules);
                DiscountTier tier = Assert.Single(discount.Tiers);
                Assert.Equal(1, tier.TierOrder);
                Assert.Equal(2, tier.Products.Count);
            });

            Discount legacy = converted.Single(discount => discount.Code == "LEGACY");
            DiscountTierProduct legacyFirst = legacy.Tiers.Single().Products.Single(product => product.ProductId == first);
            DiscountTierProduct legacySecond = legacy.Tiers.Single().Products.Single(product => product.ProductId == second);
            Assert.True(legacyFirst.IsRequired);
            Assert.Equal(2, legacyFirst.MinQuantity);
            Assert.Equal(2, legacyFirst.MaxQuantity);
            Assert.True(legacySecond.IsRequired);
            Assert.Null(legacySecond.MinQuantity);
            Assert.Null(legacySecond.MaxQuantity);

            Discount configured = converted.Single(discount => discount.Code == "NEW-COMBO");
            DiscountTier configuredTier = Assert.Single(configured.Tiers);
            Assert.Equal(VolumeRewardScope.AllPresentTierProducts, configuredTier.RewardScope);
            Assert.Equal(1, configuredTier.MinDistinctProducts);
            Assert.Equal(2, configuredTier.MaxDistinctProducts);
            DiscountTierProduct configuredFirst = configuredTier.Products.Single(product => product.ProductId == first);
            DiscountTierProduct configuredSecond = configuredTier.Products.Single(product => product.ProductId == second);
            Assert.True(configuredFirst.IsRequired);
            Assert.Equal(2, configuredFirst.MinQuantity);
            Assert.Null(configuredFirst.MaxQuantity);
            Assert.False(configuredSecond.IsRequired);
            Assert.Equal(1, configuredSecond.MinQuantity);
            Assert.Equal(1, configuredSecond.MaxQuantity);

            IReadOnlyList<DiscountCandidate> loaded = await scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>().LoadRunningAsync(now, excludeRequiresCode: true, cancellationToken: cancellationToken);
            DiscountCandidate loadedCandidate = Assert.Single(loaded, item => item.Scheme.Id == configured.Id);
            Assert.Equal(DiscountCategory.Volume, loadedCandidate.Scheme.Category);
            Assert.Null(loadedCandidate.Scheme.ComboRules);

            var quoteInput = new QuoteDiscountsInput(Guid.NewGuid(), [], [], Guid.NewGuid(), [],
                [
                    new QuoteDiscountLine(Guid.NewGuid(), first, null, 3, 10_000, 1, []),
                    new QuoteDiscountLine(Guid.NewGuid(), second, null, 2, 10_000, 1, [])
                ]);
            var clock = new TestClock(now);
            var quoteHandler = new QuoteDiscountsQueryHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>(),
                clock,
                NullLogger<QuoteDiscountsQueryHandler>.Instance);
            Result<DiscountQuoteResponse> quote = await quoteHandler.Handle(new QuoteDiscountsQuery(quoteInput), cancellationToken);
            Assert.True(quote.IsSuccess);
            Assert.Equal(1_500, quote.Value.DiscountMinorUnits);
            Assert.Contains(quote.Value.Applied, discount => discount.DiscountId == configured.Id);

            var reserveHandler = new ReserveDiscountsCommandHandler(discounts,
                scope.ServiceProvider.GetRequiredService<IDiscountReservationCommandRepository>(), clock, unitOfWork,
                scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>(),
                NullLogger<ReserveDiscountsCommandHandler>.Instance);
            Result<DiscountReservationResponse> reservation = await reserveHandler.Handle(
                new ReserveDiscountsCommand(Guid.NewGuid(), "combo-order-test", quoteInput), cancellationToken);
            Assert.True(reservation.IsSuccess);
            Assert.Equal(quote.Value.DiscountMinorUnits, reservation.Value.Quote.DiscountMinorUnits);
            Assert.Equal(Assert.Single(quote.Value.Applied).Allocations.ToArray(),
                Assert.Single(reservation.Value.Quote.Applied).Allocations.ToArray());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static string ComboJson(Guid first, Guid second) =>
        $$"""
        {"MinimumDistinctProducts":1,"MaximumDistinctProducts":2,"RewardScope":1,"Products":[{"ProductId":"{{first}}","IsRequired":true,"Comparison":2,"Quantity":2},{"ProductId":"{{second}}","IsRequired":false,"Comparison":1,"Quantity":1}]}
        """;

    private sealed class TestClock(DateTime now) : IDateTimeProvider
    {
        public DateTime UtcNow => now;
        public DateTime Now => now;
    }
}
