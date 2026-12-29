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
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class ComboRulesMigrationTests
{
    [Fact]
    public async Task Legacy_combo_survives_migration_and_configured_rules_round_trip_through_the_quote_loader()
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
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString }).Build();
        await using ServiceProvider provider = new ServiceCollection().AddEngagementModule(configuration).BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        EngagementDbContext applicationDb = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
        IDiscountRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountRepository>();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        try
        {
            await db.Database.MigrateAsync("20261205143646_ReplaceDiscountTierFractionBoundsWithDecimalQuantities", cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @Id uniqueidentifier = NEWID();
                INSERT INTO [engagement].[Discounts]
                    (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                     MaximumDiscountAmount, QuantityUnit, MinimumQuantity, IsExclusive, IsActive,
                     Priority, UsageLimit, UsageCount, ReservedUsageCount, MaximumDiscountedQuantity,
                     DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
                VALUES (@Id, 'Legacy combo', 'LEGACY', 0, 'Combo', 'Percent', 3, 0,
                        0, 'Piece', 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, {now});
                INSERT INTO [engagement].[DiscountProducts] (Id, DiscountId, ProductId, Quantity)
                VALUES (NEWID(), @Id, {first}, 2), (NEWID(), @Id, {second}, 0);
                """, cancellationToken);
            var rules = new ComboDiscountRules(1, 2, ComboRewardScope.QualifiedProducts,
                [
                    new ComboProductCondition(first, true, ComboQuantityComparison.AtLeast, 2),
                    new ComboProductCondition(second, false, ComboQuantityComparison.Exact, 1)
                ]);
            Result<Discount> created = Discount.Create("New combo", "NEW-COMBO", DiscountCategory.Combo,
                PromotionValueKind.Percent, 3, 0, 0, 0, false, false, 1, 0, null, null, now);
            Assert.True(created.IsSuccess);
            Discount scheme = created.Value;
            Assert.True(scheme.ReplaceTargets([first, second], [], [], [], [], []).IsSuccess);
            Assert.True(scheme.ConfigureComboRules(rules).IsSuccess);
            discounts.Insert(scheme);
            Result beforeMigration = await applicationDb.SaveAsync(
                DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
            Assert.True(beforeMigration.IsFailure);
            Assert.Equal(DiscountErrors.StorageSchemaOutOfDate, beforeMigration.Error);

            await db.Database.MigrateAsync(cancellationToken);
            Discount legacy = await db.Set<Discount>().Include(discount => discount.Products).SingleAsync(cancellationToken);
            Assert.Null(legacy.ComboRules);
            Assert.Equal(2, legacy.Products.Single(product => product.ProductId == first).Quantity);
            Assert.Equal(0, legacy.Products.Single(product => product.ProductId == second).Quantity);
            Result afterMigration = await applicationDb.SaveAsync(
                DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
            Assert.True(afterMigration.IsSuccess);
            IDiscountAdminPersistence admin = scope.ServiceProvider.GetRequiredService<IDiscountAdminPersistence>();
            Assert.True(scheme.ConfigureComboRules(rules with { RewardScope = ComboRewardScope.AllPresentProducts }).IsSuccess);
            Assert.True((await admin.ApplyAdminUpdateAsync(scheme, cancellationToken)).IsSuccess);
            await applicationDb.SaveChangesAsync(cancellationToken);

            await using var sql = new SqlConnection(connection.ConnectionString);
            await sql.OpenAsync(cancellationToken);
            IReadOnlyList<DiscountCandidate> loaded = await DiscountSchemeLoader.LoadRunningAsync(
                sql, now, excludeRequiresCode: true, cancellationToken: cancellationToken);
            DiscountCandidate loadedCandidate = Assert.Single(loaded, item => item.Scheme.Id == scheme.Id);
            ComboDiscountRules loadedRules = Assert.IsType<ComboDiscountRules>(loadedCandidate.Scheme.ComboRules);
            Assert.Equal(ComboRewardScope.AllPresentProducts, loadedRules.RewardScope);
            Assert.Equal(rules.Products, loadedRules.Products);
            Assert.Null(Assert.Single(loaded, item => item.Scheme.Id == legacy.Id).Scheme.ComboRules);

            var quoteInput = new QuoteDiscountsInput(Guid.NewGuid(), [], [], Guid.NewGuid(), [],
                [
                    new QuoteDiscountLine(Guid.NewGuid(), first, null, 3, 10_000, 1, []),
                    new QuoteDiscountLine(Guid.NewGuid(), second, null, 2, 10_000, 1, [])
                ]);
            ComboQualification qualified = loadedRules.Evaluate(quoteInput.Lines.Select(line => (line.ProductId, line.Quantity)));
            Assert.True(qualified.IsEligible);
            Assert.Equal(1, qualified.QualifiedCount);
            var clock = new TestClock(now);
            var quoteHandler = new QuoteDiscountsQueryHandler(
                new DbConnectionFactory(connection.ConnectionString),
                clock,
                NullLogger<QuoteDiscountsQueryHandler>.Instance);
            Result<DiscountQuoteResponse> quote = await quoteHandler.Handle(new QuoteDiscountsQuery(quoteInput), cancellationToken);
            Assert.True(quote.IsSuccess);
            Assert.Equal(1_500, quote.Value.DiscountMinorUnits);
            Assert.Equal(MobilePromotionStatusCodes.Applied, MobilePromotionStatusPolicy.ResolveStatusCode(
                loadedCandidate, [], quote.Value.Applied.Any(discount => discount.DiscountId == scheme.Id),
                quoteInput.PaymentMethodId, [], qualified.IsEligible));

            var reserveHandler = new ReserveDiscountsCommandHandler(discounts,
                scope.ServiceProvider.GetRequiredService<IDiscountReservationRepository>(), clock, applicationDb,
                new DbConnectionFactory(connection.ConnectionString),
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

    private sealed class TestClock(DateTime now) : IDateTimeProvider
    {
        public DateTime UtcNow => now;
        public DateTime Now => now;
    }
}
