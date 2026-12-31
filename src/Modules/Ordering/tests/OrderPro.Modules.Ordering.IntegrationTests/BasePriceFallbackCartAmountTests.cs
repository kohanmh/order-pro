using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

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
        (Cart cart, CartCommandRepository repository) = CreateCart(context);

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
        (Cart cart, CartCommandRepository repository) = CreateCart(context);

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
            UserId,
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
            UserId,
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
        (Cart cart, CartCommandRepository repository) = CreateCart(context);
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
        (Cart cart, CartCommandRepository repository) = CreateCart(context);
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
        (Cart cart, CartCommandRepository repository) = CreateCart(context);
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

    private static (Cart Cart, CartCommandRepository Repository) CreateCart(OrderingDbContext context)
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        context.Set<Cart>().Add(cart);
        return (cart, new CartCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)));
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

    private sealed class FactsClient : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [PublicFacts()]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(PublicFacts()));

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        private static CatalogProductDiscountFacts PublicFacts() =>
            new(ProductId, "Golrang tablecloth 10m", "5100060", "piece", 1, 0, 1, 1, 10m, [], null, null);
    }

    private sealed class AudienceClient : ICustomerStoreAccessApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(
                    customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class NoDiscountClient : IEngagementPricingApi, IEngagementReservationApi
    {
        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            long subtotal = quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    .. previewLines.Select(line => new EngagementCartPricePreview(
                        line.ProductId,
                        0m,
                        line.Quantity,
                        line.ItemId,
                        0,
                        line.UnitPriceMinorUnits,
                        0m,
                        line.Quantity,
                        line.CorrelationId))
                ],
                new EngagementCartQuote(subtotal, 0, subtotal, [])));
        }

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    .. lines.Select(line => new EngagementCartPricePreview(
                        line.ProductId,
                        0m,
                        line.Quantity,
                        line.ItemId,
                        0,
                        line.UnitPriceMinorUnits,
                        0m,
                        line.Quantity,
                        line.CorrelationId))
                ],
                null));

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [],
                new EngagementCartQuote(subtotal, 0, subtotal, [])));
        }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc,
            int limit,
            DateTime? afterExpiresAtUtc = null,
            Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
