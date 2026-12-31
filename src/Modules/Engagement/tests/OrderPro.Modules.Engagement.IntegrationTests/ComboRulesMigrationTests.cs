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
            await db.Database.MigrateAsync("20261205143646_ReplaceDiscountTierFractionBoundsWithDecimalQuantities", cancellationToken);
            await principal.GrantAsync(cancellationToken);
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
            discounts.Add(scheme);
            Result beforeMigration = await unitOfWork.SaveAsync(
                DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
            Assert.True(beforeMigration.IsFailure);
            Assert.Equal(DiscountErrors.StorageSchemaOutOfDate, beforeMigration.Error);

            await db.Database.MigrateAsync(cancellationToken);
            Discount legacy = await db.Set<Discount>().Include(discount => discount.Products).SingleAsync(cancellationToken);
            Assert.Null(legacy.ComboRules);
            Assert.Equal(2, legacy.Products.Single(product => product.ProductId == first).Quantity);
            Assert.Equal(0, legacy.Products.Single(product => product.ProductId == second).Quantity);
            Result afterMigration = await unitOfWork.SaveAsync(
                DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
            Assert.True(afterMigration.IsSuccess);
            IDiscountAdminPersistence admin = scope.ServiceProvider.GetRequiredService<IDiscountAdminPersistence>();
            Assert.True(scheme.ConfigureComboRules(rules with { RewardScope = ComboRewardScope.AllPresentProducts }).IsSuccess);
            IEngagementMutationCommitter committer = scope.ServiceProvider.GetRequiredService<IEngagementMutationCommitter>();
            EngagementMutationCommit committed = await committer.CommitAsync(
                EngagementIdempotencyOperations.Mutation("fixture-combo-update", IdempotencyFingerprint.Compute("combo-update", scheme.Id)),
                scheme.Id, now, DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken,
                ct => admin.ApplyAdminUpdateAsync(scheme, ct));
            Assert.True(committed.Applied);
            Assert.True(committed.Result.IsSuccess);
            IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking()
                .SingleAsync(row => row.IdempotencyKey == "fixture-combo-update", cancellationToken);
            Assert.Equal(scheme.Id, receipt.ResourceId);
            Assert.NotNull(receipt.CompletedAtUtc);

            IReadOnlyList<DiscountCandidate> loaded = await scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>().LoadRunningAsync(
                now, excludeRequiresCode: true, cancellationToken: cancellationToken);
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
                scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>(),
                clock,
                NullLogger<QuoteDiscountsQueryHandler>.Instance);
            Result<DiscountQuoteResponse> quote = await quoteHandler.Handle(new QuoteDiscountsQuery(quoteInput), cancellationToken);
            Assert.True(quote.IsSuccess);
            Assert.Equal(1_500, quote.Value.DiscountMinorUnits);
            Assert.Equal(MobilePromotionStatusCodes.Applied, MobilePromotionStatusPolicy.ResolveStatusCode(
                loadedCandidate, [], quote.Value.Applied.Any(discount => discount.DiscountId == scheme.Id),
                quoteInput.PaymentMethodId, [], qualified.IsEligible));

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

    private sealed class TestClock(DateTime now) : IDateTimeProvider
    {
        public DateTime UtcNow => now;
        public DateTime Now => now;
    }
}
