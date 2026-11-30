using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class CartQuoteApplierEfRegressionTests
{
    private const string TargetBarcode = "6260010519860";
    private const long TargetUnitPrice = 7_926_700;
    private static readonly DateTime At = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorBranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid TargetProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherProductId = Guid.Parse("20000000-0000-0000-0000-000000000002");

    [Fact]
    public void New_item_is_present_once_in_tracked_cart_and_once_as_added_entity()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateTrackedCart(context);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);

        Assert.True(applied.IsSuccess);
        Guid itemId = applied.Value.Id;
        Assert.Single(cart.Items, item => item.Id == itemId);

        EntityEntry<CartItem> entry = Assert.Single(
            context.ChangeTracker.Entries<CartItem>(),
            tracked => tracked.Entity.Id == itemId);
        Assert.Equal(EntityState.Added, entry.State);
    }

    [Fact]
    public async Task Immediate_add_response_matches_persisted_shape_before_discount_threshold()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);

        Assert.True(applied.IsSuccess);
        CartResponse immediate = await PriceAsync(cart, cart.Items.ToArray());
        CartItem[] persistedShape = context.ChangeTracker.Entries<CartItem>()
            .Select(entry => entry.Entity)
            .OrderBy(item => item.Id)
            .ToArray();
        CartResponse reloaded = await PriceAsync(cart, persistedShape);

        CartItemResponse[] immediateItems =
            [.. immediate.VendorBranches.SelectMany(branch => branch.Items)];
        Assert.Equal(immediateItems.Length, immediateItems.Select(item => item.Id).Distinct().Count());
        CartItemResponse target = Assert.Single(
            immediateItems,
            item => item.Id == applied.Value.Id);
        CartItemResponse reloadedTarget = Assert.Single(
            reloaded.VendorBranches.SelectMany(branch => branch.Items),
            item => item.Id == applied.Value.Id);
        Assert.Equal(1, target.Quantity);
        Assert.Equal(0m, target.Price.CurrentMarginPercent);
        Assert.Equal(4m, target.Price.MaxMarginPercent);
        Assert.Empty(target.AppliedDiscounts ?? []);
        Assert.NotEqual(8m, target.Price.CurrentMarginPercent);

        Assert.Equal(3, immediate.VendorBranches.SelectMany(branch => branch.Items).Sum(item => item.Quantity));
        Assert.Equal(reloaded.TotalMinorUnits, immediate.TotalMinorUnits);
        Assert.Equal(reloaded.DiscountMinorUnits, immediate.DiscountMinorUnits);
        Assert.Equal(reloadedTarget.Quantity, target.Quantity);
        Assert.Equal(reloadedTarget.Price.FinalPrice, target.Price.FinalPrice);
        Assert.Equal(reloadedTarget.Price.CurrentMarginPercent, target.Price.CurrentMarginPercent);
        Assert.Equal(reloadedTarget.AppliedDiscounts, target.AppliedDiscounts);
        Assert.Equal(reloaded.VendorBranches.SelectMany(branch => branch.Items).Count(), immediateItems.Length);
    }

    [Fact]
    public async Task Increasing_target_quantity_to_two_applies_four_percent_once()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);
        Result<CartItem> first = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);
        Assert.True(first.IsSuccess);

        Result<CartItem> updated = CartQuoteApplier.Apply(
            repository,
            cart,
            first.Value,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 2);
        Assert.True(updated.IsSuccess);

        CartResponse response = await PriceAsync(cart, cart.Items.ToArray());
        CartItemResponse target = Assert.Single(
            response.VendorBranches.SelectMany(branch => branch.Items),
            item => item.Id == first.Value.Id);

        Assert.Equal(4, response.VendorBranches.SelectMany(branch => branch.Items).Sum(item => item.Quantity));
        Assert.Equal(2, target.Quantity);
        Assert.Equal(4m, target.Price.CurrentMarginPercent);
        Assert.Equal(4m, target.Price.MaxMarginPercent);
        CartLineAppliedDiscountResponse discount = Assert.Single(target.AppliedDiscounts ?? []);
        Assert.Equal(4m, discount.Percent);
        Assert.Equal(634_136, discount.AmountMinorUnits);
    }

    private static (Cart Cart, CartRepository Repository) CreateTrackedCart(
        OrderingDbContext context,
        bool includeOtherProduct = false)
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        if (includeOtherProduct)
        {
            CartItem other = CartItem.Create(
                cart.Id,
                OtherProductId,
                Guid.Parse("30000000-0000-0000-0000-000000000002"),
                VendorId,
                VendorBranchId,
                Guid.Parse("40000000-0000-0000-0000-000000000002"),
                quantity: 2,
                price: 1_000_000,
                currency: "IRR",
                pricedAt: At,
                validFrom: At,
                validUntil: null).Value;
            cart.AddItem(other);
        }

        context.Carts.Add(cart);
        return (cart, new CartRepository(context));
    }

    private static async Task<CartResponse> PriceAsync(Cart cart, IReadOnlyList<CartItem> items)
    {
        CartResponse response = CartResponseFactory.Create(cart, items, replayed: false);
        return await CartDisplayPriceApplier.ApplyCartAsync(
            response,
            new FactsClient(),
            new CustomerClient(),
            new FourPercentThresholdDiscountClient(),
            "token",
            CancellationToken.None);
    }

    private static CatalogDiscountFacts Facts(Guid productId, string sku) =>
        new(productId, sku, sku, "piece", 1, 0, 1, 1, 0m, [], null, null);

    private static VerifiedQuote Quote(Guid productId, long price) =>
        new(
            productId == TargetProductId
                ? Guid.Parse("30000000-0000-0000-0000-000000000001")
                : Guid.Parse("30000000-0000-0000-0000-000000000002"),
            productId,
            VendorId,
            VendorBranchId,
            productId == TargetProductId
                ? Guid.Parse("40000000-0000-0000-0000-000000000001")
                : Guid.Parse("40000000-0000-0000-0000-000000000002"),
            price,
            0m,
            "vendor_price",
            "regression",
            "Vendor",
            "IRR",
            At,
            At,
            null,
            1,
            null,
            null);

    private sealed class FactsClient : ICatalogRuleClient
    {
        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                productIds.Distinct().ToDictionary(
                    id => id,
                    id => Facts(id, id == TargetProductId ? TargetBarcode : "OTHER"))));

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Facts(
                productId,
                productId == TargetProductId ? TargetBarcode : "OTHER")));
    }

    private sealed class CustomerClient : ICustomerRuleClient
    {
        public Task<Result<CustomerDiscountFacts>> GetAsync(
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new CustomerDiscountFacts(
                customerId,
                storeId,
                [],
                [],
                null,
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty)));
    }

    private sealed class FourPercentThresholdDiscountClient : IEngagementDiscountClient
    {
        private static readonly Guid DiscountId = Guid.Parse("50000000-0000-0000-0000-000000000001");

        public Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategories,
            IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<CartPricePreviewLine> lines,
            string bearer,
            CancellationToken cancellationToken,
            IReadOnlyList<string>? couponCodes = null) =>
            Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>(
                [.. lines.Select(line => new CartPricePreviewResult(
                    line.ProductId,
                    DiscountPercent: 0m,
                    ItemId: line.ItemId,
                    MaxMarginPercent: 4m))]));

        public Task<Result<CheckoutDiscountQuote>> QuoteAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategories,
            IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons,
            IReadOnlyList<DiscountQuoteLine> lines,
            string bearer,
            CancellationToken cancellationToken,
            Guid? paymentMethodId = null)
        {
            long subtotal = lines.Sum(line => checked(line.UnitPriceMinorUnits * line.Quantity));
            if (lines.Sum(line => line.Quantity) < 4)
            {
                return Task.FromResult(Result.Success(new CheckoutDiscountQuote(
                    subtotal,
                    0,
                    subtotal,
                    [])));
            }

            DiscountAllocation[] allocations =
            [
                .. lines.Select(line => new DiscountAllocation(
                    line.ItemId,
                    (long)decimal.Round(
                        line.UnitPriceMinorUnits * line.Quantity * 0.04m,
                        0,
                        MidpointRounding.AwayFromZero)))
            ];
            long discount = allocations.Sum(allocation => allocation.AmountMinorUnits);
            AppliedCheckoutDiscount applied = new(
                DiscountId,
                "Volume 4%",
                "VOL4",
                discount,
                lines.Sum(line => line.Quantity),
                allocations);
            return Task.FromResult(Result.Success(new CheckoutDiscountQuote(
                subtotal,
                discount,
                subtotal - discount,
                [applied])));
        }

        public Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategories,
            IReadOnlyList<Guid> storeCategories,
            string bearer,
            CancellationToken cancellationToken,
            IReadOnlyList<string>? couponCodes = null) => throw new NotSupportedException();

        public Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategories,
            IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons,
            IReadOnlyList<DiscountQuoteAlternative> alternatives,
            string bearer,
            CancellationToken cancellationToken,
            Guid? paymentMethodId = null) => throw new NotSupportedException();

        public Task<Result<CheckoutDiscountReservation>> ReserveAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategories,
            IReadOnlyList<Guid> storeCategories,
            Guid paymentMethodId,
            IReadOnlyList<string> coupons,
            IReadOnlyList<DiscountQuoteLine> lines,
            string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> ReleaseAsync(
            Guid reservationId,
            Guid orderId,
            string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> CommitAsync(
            Guid reservationId,
            Guid orderId,
            string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
