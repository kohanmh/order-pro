using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.IntegrationTests;

/// <summary>
/// Stage Trace 5c21ae23…: offer without VendorPrices fell back through by-ids card
/// basePrice (tax-exclusive 6_545_455.45) and CartPricing.ToMinorUnits rejected IRR.
/// Registered catalog.Products.BasePrice is 7_200_001 (tax-inclusive).
/// </summary>
public sealed class BasePriceFallbackCartAmountTests
{
    private static readonly DateTime At = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorBranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid ProductId = Guid.Parse("278bb43d-c618-49c8-962d-e41407727b00");
    private static readonly Guid VendorProductId = Guid.Parse("30000000-0000-0000-0000-000000000010");
    private const decimal CardDisplayNet = 6_545_455.45m;
    private const long RegisteredBasePrice = 7_200_001;
    private const int Quantity = 20;

    [Fact]
    public void Pre_fix_card_display_net_is_rejected_by_to_minor_units()
    {
        Result<long> minor = CartPricing.ToMinorUnits(CardDisplayNet, "IRR");
        Assert.True(minor.IsFailure);
        Assert.Equal(CartErrors.AmountNotRepresentable.Code, minor.Error.Code);
    }

    [Fact]
    public void Apply_rejects_card_display_net_and_does_not_insert_item()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateCart(context);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(CardDisplayNet, "base_price"),
            Facts(),
            Quantity);

        Assert.True(applied.IsFailure);
        Assert.Equal(CartErrors.AmountNotRepresentable.Code, applied.Error.Code);
        Assert.Empty(cart.Items);
        Assert.Empty(context.ChangeTracker.Entries<CartItem>());
    }

    [Fact]
    public async Task Apply_persists_registered_base_price_and_matches_get_cart_shape()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateCart(context);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(RegisteredBasePrice, "base_price"),
            Facts(),
            Quantity);

        Assert.True(applied.IsSuccess);
        Assert.Equal(RegisteredBasePrice, applied.Value.UnitPriceMinorUnits);
        Assert.Equal(Quantity, applied.Value.Quantity);
        Assert.Equal(RegisteredBasePrice * Quantity, applied.Value.UnitPriceMinorUnits * applied.Value.Quantity);

        CartResponse immediate = CartResponseFactory.Create(cart, cart.Items.ToArray(), replayed: false);
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            immediate,
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            "token",
            CancellationToken.None);

        CartItemResponse line = Assert.Single(priced.VendorBranches.SelectMany(branch => branch.Items));
        Assert.Equal(applied.Value.Id, line.Id);
        Assert.Equal(Quantity, line.Quantity);
        Assert.Equal(VendorBranchId, priced.VendorBranches[0].VendorBranchId);
        // Wire/storage unit is the registered tax-inclusive list price.
        Assert.Equal(RegisteredBasePrice, line.UnitPriceMinorUnits);
        Assert.Equal(0, priced.DiscountMinorUnits);
        Assert.Empty(line.AppliedDiscounts ?? []);

        // Same items / same rowVersion → add-products display matches GET /carts.
        CartResponse reloaded = await CartDisplayPriceApplier.ApplyCartAsync(
            CartResponseFactory.Create(cart, cart.Items.ToArray(), replayed: false),
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            "token",
            CancellationToken.None);
        CartItemResponse reloadedLine = Assert.Single(reloaded.VendorBranches.SelectMany(branch => branch.Items));
        Assert.Equal(priced.SubtotalMinorUnits, reloaded.SubtotalMinorUnits);
        Assert.Equal(priced.DiscountMinorUnits, reloaded.DiscountMinorUnits);
        Assert.Equal(priced.TotalMinorUnits, reloaded.TotalMinorUnits);
        Assert.Equal(line.UnitPriceMinorUnits, reloadedLine.UnitPriceMinorUnits);
        Assert.Equal(line.Quantity, reloadedLine.Quantity);
        Assert.Equal(line.Price.FinalPrice, reloadedLine.Price.FinalPrice);
        Assert.Equal(line.AppliedDiscounts, reloadedLine.AppliedDiscounts);
    }

    [Fact]
    public void Apply_keeps_vendor_price_when_present_and_ignores_card_net()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateCart(context);
        const long vendorPrice = 6_900_000;

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(vendorPrice, "vendor_price"),
            Facts(),
            Quantity);

        Assert.True(applied.IsSuccess);
        Assert.Equal(vendorPrice, applied.Value.UnitPriceMinorUnits);
        Assert.NotEqual(RegisteredBasePrice, applied.Value.UnitPriceMinorUnits);
    }

    [Fact]
    public void Base_price_validity_timestamp_is_not_a_price_change_signal()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateCart(context);
        VerifiedQuote stored = QuoteAt(RegisteredBasePrice, "base_price", At);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            stored,
            Facts(),
            Quantity);

        Assert.True(applied.IsSuccess);
        Result liveValidation = CartPricing.ValidateLiveQuote(
            applied.Value,
            QuoteAt(RegisteredBasePrice, "base_price", At.AddMinutes(10)));

        Assert.True(liveValidation.IsSuccess);
    }

    [Fact]
    public void Unknown_empty_price_source_is_not_treated_as_base_price()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateCart(context);
        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            QuoteAt(RegisteredBasePrice, "base_price", At),
            Facts(),
            Quantity);

        Assert.True(applied.IsSuccess);
        Result liveValidation = CartPricing.ValidateLiveQuote(
            applied.Value,
            QuoteAt(RegisteredBasePrice, "", At.AddMinutes(10)));

        Assert.True(liveValidation.IsFailure);
        Assert.Equal(CartErrors.PriceChanged.Code, liveValidation.Error.Code);
    }

    private static (Cart Cart, CartRepository Repository) CreateCart(OrderingDbContext context)
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        context.Carts.Add(cart);
        return (cart, new CartRepository(context));
    }

    private static CatalogDiscountFacts Facts() =>
        new(ProductId, "Golrang tablecloth 10m", "5100060", "piece", 1, 0, 1, 1, 10m, [], null, null);

    private static VerifiedQuote Quote(decimal sellPrice, string source) =>
        QuoteAt(sellPrice, source, At);

    private static VerifiedQuote QuoteAt(decimal sellPrice, string source, DateTime validFromUtc) =>
        new(
            VendorProductId,
            ProductId,
            VendorId,
            VendorBranchId,
            source == "vendor_price" ? Guid.Parse("40000000-0000-0000-0000-000000000010") : Guid.Empty,
            sellPrice,
            0m,
            source,
            source == "base_price" ? $"base-price:{ProductId:D}" : "vendor-price:regression",
            "Golpakhsh 1 Mashhad",
            "IRR",
            At,
            validFromUtc,
            null,
            1,
            null,
            null);

    private sealed class FactsClient : ICatalogRuleClient
    {
        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid? storeId, string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                new Dictionary<Guid, CatalogDiscountFacts> { [ProductId] = Facts() }));

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId, Guid customerId, Guid? storeId, string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Facts()));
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
