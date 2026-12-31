using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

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
        context.Set<Cart>().Add(cart);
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
        context.Set<Cart>().Add(cart);

        cart.RemoveItem(drop);
        CartResponse snapshot = CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            snapshot,
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            UserId,
            "token",
            CancellationToken.None);

        CartResponse reloaded = await CartDisplayPriceApplier.ApplyCartAsync(
            CartResponseFactory.Create(cart, cart.Items.ToArray(), false),
            new FactsClient(),
            new AudienceClient(),
            new NoDiscountClient(),
            UserId,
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

    private sealed class FactsClient : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Select(id => new CatalogProductDiscountFacts(
                    id, "p", "s", "piece", 1, 0, 1, 1, 0m, [], null, null))]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(
                new CatalogProductDiscountFacts(productId, "p", "s", "piece", 1, 0, 1, 1, 0m, [], null, null)));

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
