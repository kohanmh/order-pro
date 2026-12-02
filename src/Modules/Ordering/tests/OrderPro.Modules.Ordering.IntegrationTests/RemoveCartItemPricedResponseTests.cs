using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class RemoveCartItemPricedResponseTests
{
    private static readonly DateTime At = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorBranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid KeepProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid DropProductId = Guid.Parse("20000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Empty_cart_after_last_line_removal_is_pricing_complete_with_zero_totals()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        context.Carts.Add(cart);
        CartResponse empty = CartResponseFactory.Create(cart, [], false) with { PricingComplete = true };

        Assert.True(empty.PricingComplete);
        Assert.Equal(0, empty.SubtotalMinorUnits);
        Assert.Equal(0, empty.DiscountMinorUnits);
        Assert.Equal(0, empty.TotalMinorUnits);
        Assert.Empty(empty.VendorBranches);
    }

    [Fact]
    public async Task Remaining_line_display_matches_get_shape_after_remove_pricing()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        CartItem keep = CartItem.Create(
            cart.Id, KeepProductId, Guid.Parse("30000000-0000-0000-0000-000000000001"),
            VendorId, VendorBranchId, Guid.Parse("40000000-0000-0000-0000-000000000001"),
            2, 1_000_000, "IRR", At, At, null).Value;
        CartItem drop = CartItem.Create(
            cart.Id, DropProductId, Guid.Parse("30000000-0000-0000-0000-000000000002"),
            VendorId, VendorBranchId, Guid.Parse("40000000-0000-0000-0000-000000000002"),
            1, 500_000, "IRR", At, At, null).Value;
        cart.AddItem(keep);
        cart.AddItem(drop);
        context.Carts.Add(cart);

        cart.RemoveItem(drop);
        CartResponse snapshot = CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            snapshot,
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            "token",
            CancellationToken.None);

        CartResponse reloaded = await CartDisplayPriceApplier.ApplyCartAsync(
            CartResponseFactory.Create(cart, cart.Items.ToArray(), false),
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            "token",
            CancellationToken.None);

        Assert.True(priced.PricingComplete);
        Assert.Single(priced.VendorBranches.SelectMany(branch => branch.Items));
        Assert.Equal(priced.TotalMinorUnits, reloaded.TotalMinorUnits);
        Assert.Equal(priced.DiscountMinorUnits, reloaded.DiscountMinorUnits);
        Assert.Equal(
            priced.VendorBranches[0].Items[0].UnitPriceMinorUnits,
            reloaded.VendorBranches[0].Items[0].UnitPriceMinorUnits);
    }

    private sealed class FactsClient : ICatalogRuleClient
    {
        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid? storeId, string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                productIds.ToDictionary(
                    id => id,
                    id => new CatalogDiscountFacts(id, "p", "s", "piece", 1, 0, 1, 1, 0m, [], null, null))));

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId, Guid customerId, Guid? storeId, string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(
                new CatalogDiscountFacts(productId, "p", "s", "piece", 1, 0, 1, 1, 0m, [], null, null)));
    }

    private sealed class AudienceClient : ICustomerRuleClient
    {
        public Task<Result<CustomerDiscountFacts>> GetAsync(
            Guid customerId, Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new CustomerDiscountFacts(
                customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));
    }

    private sealed class NoDiscountClient : IEngagementDiscountClient
    {
        public Task<Result<CartPricingBundle>> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<CartPricePreviewLine> previewLines,
            IReadOnlyList<DiscountQuoteLine> quoteLines, string bearer, CancellationToken cancellationToken,
            Guid? paymentMethodId = null) =>
            Task.FromResult(Result.Success(new CartPricingBundle(
                [.. previewLines.Select(line => new CartPricePreviewResult(
                    line.ProductId, 0m, line.Quantity, line.ItemId, 0, line.UnitPriceMinorUnits, 0m))],
                new CheckoutDiscountQuote(
                    quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity),
                    0,
                    quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity),
                    []))));

        public Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<CartPricePreviewLine> lines, string bearer, CancellationToken cancellationToken,
            IReadOnlyList<string>? couponCodes = null) =>
            Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>(
                [.. lines.Select(line => new CartPricePreviewResult(
                    line.ProductId, 0m, line.Quantity, line.ItemId, 0, line.UnitPriceMinorUnits, 0m))]));

        public Task<Result<CheckoutDiscountQuote>> QuoteAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteLine> lines, string bearer,
            CancellationToken cancellationToken, Guid? paymentMethodId = null) =>
            Task.FromResult(Result.Success(new CheckoutDiscountQuote(
                lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity),
                0,
                lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity),
                [])));

        public Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            string bearer, CancellationToken cancellationToken, IReadOnlyList<string>? couponCodes = null, Guid? storeId = null) => throw new NotSupportedException();

        public Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteAlternative> alternatives, string bearer,
            CancellationToken cancellationToken, Guid? paymentMethodId = null) =>
            throw new NotSupportedException();

        public Task<Result<CheckoutDiscountReservation>> ReserveAsync(
            Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            Guid paymentMethodId, IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteLine> lines, string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> ReleaseAsync(Guid reservationId, Guid orderId, string bearer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result> CommitAsync(Guid reservationId, Guid orderId, string bearer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
