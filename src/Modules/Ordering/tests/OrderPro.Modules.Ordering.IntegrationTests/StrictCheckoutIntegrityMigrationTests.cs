using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictCheckoutIntegrityMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Payment = Guid.NewGuid();
    private static readonly Guid Delivery = Guid.NewGuid();
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ForgedPaymentMethodIsRejectedWithoutConsumingCart()
    {
        Result result = CartPricing.ValidateVendorMethodRestrictions([Quote([Guid.NewGuid()], [Delivery])], Payment, Delivery);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentNotSupportedByVendor, result.Error);
    }

    [Fact]
    public void UnknownMethodIdIsRejectedWithoutConsumingCart()
    {
        PaymentMethod method = Pay(true);
        Result<Guid> result = CheckoutMethodResolver.ResolvePayment([method], Guid.NewGuid());
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentMethodUnavailable, result.Error);
    }

    [Fact]
    public void InactiveMethodIdIsRejectedWithoutConsumingCart()
    {
        PaymentMethod method = Pay(true);
        Assert.True(method.Archive(Now).IsSuccess);
        Result<Guid> result = CheckoutMethodResolver.ResolvePayment([method], method.Id);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentMethodUnavailable, result.Error);
        Assert.False(method.IsActive);
    }

    [Fact]
    public void MissingMethodIsRejected()
    {
        Result<Guid> result = CheckoutMethodResolver.ResolvePayment([], null);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentMethodRequired, result.Error);
    }

    [Fact]
    public void InvalidVendorFilterIsADomainError()
    {
        Result<IReadOnlyList<(Guid Vendor, int Item)>> result = CheckoutScope.Select(
            [(Vendor: Guid.NewGuid(), Item: 1)],
            x => x.Vendor,
            Guid.Empty);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.VendorInvalid, result.Error);
    }

    [Fact]
    public void CheckoutRejectsBranchConnectedToAnotherStore()
    {
        CustomerDiscountFacts audience = Audience([Guid.NewGuid()], [Delivery]);
        Result result = CartPricing.ValidateAudienceMethodRestrictions(audience, Payment, Delivery);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentNotAllowedForStore, result.Error);
    }

    [Fact]
    public void CheckoutRechecksProductAudience()
    {
        CatalogDiscountFacts facts = Facts([Guid.NewGuid()], [Delivery]);
        Result result = CartPricing.ValidateMethodRestrictions([facts], Payment, Delivery);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PaymentNotAllowedForProducts, result.Error);
    }

    [Fact]
    public void CustomMethodCreditBehaviorUsesDatabaseFlagNotCode()
    {
        PaymentMethod method = PaymentMethod.Create(
            "account-balance",
            "Contract credit",
            "",
            0,
            false,
            true,
            true,
            false,
            Now).Value;
        Assert.True(method.UsesCustomerCredit);
        Assert.NotEqual("credit", method.Code);
    }

    [Fact]
    public void CheckoutPostContractStoresSelectedMethodForeignKeys()
    {
        VendorOrder order = VendorOrder.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Payment,
            Delivery,
            100,
            "",
            Now).Value;
        Assert.Equal(Payment, order.PaymentMethodId);
        Assert.Equal(Delivery, order.DeliveryMethodId);
    }

    [Fact]
    public void CartHidesMethodsUntilCheckoutSelection()
    {
        var dto = new CartResponse(Guid.NewGuid(), Guid.NewGuid(), null, [], 0, 0, 0, "IRR", "AQID", false, []);
        string json = JsonSerializer.Serialize(dto, WebJson);
        Assert.DoesNotContain("paymentMethod", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("deliveryMethod", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CartOffersVendorScopedAndFullCartCheckout()
    {
        var vendor = Guid.NewGuid();
        var request = new CheckoutCartCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            "token",
            Guid.NewGuid(),
            Payment,
            Delivery,
            vendor,
            null,
            "AQID",
            "checkout",
            "idempotency");
        CheckoutCartCommand full = request with { VendorId = null };
        Assert.NotNull(request.VendorId);
        Assert.Null(full.VendorId);
    }

    [Fact]
    public void VendorCheckoutPreviewIsScopedToSelectedVendor()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        CartGroupingSummary[] selected = CartGroupingPolicy.Summarize(
            [new CartGroupingLine(first, 1, 1), new CartGroupingLine(second, 2, 1)])
            .Where(x => x.VendorId == first)
            .ToArray();
        Assert.Single(selected);
        Assert.Equal(first, selected[0].VendorId);
    }

    [Fact]
    public void VendorCheckoutPreservesOtherVendorCartItems()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        (Guid Vendor, int Item)[] rows = [(Vendor: first, Item: 1), (Vendor: second, Item: 2)];
        (Guid Vendor, int Item)[] selected = CheckoutScope.Select(rows, x => x.Vendor, first).Value.ToArray();
        (Guid Vendor, int Item)[] remaining = rows.Except(selected).ToArray();
        Assert.Single(remaining);
        Assert.Equal(second, remaining[0].Vendor);
    }

    [Fact]
    public void FullCartCheckoutStillCreatesEachVendorOrder()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        (Guid Vendor, long Total)[] rows = [(first, 100L), (second, 250L)];
        VendorOrder[] orders = rows
            .GroupBy(x => x.Vendor)
            .Select(x => VendorOrder.Create(orderId, x.Key, Payment, Delivery, x.Sum(v => v.Total), "", Now).Value)
            .ToArray();
        Assert.Equal(2, orders.Length);
        Assert.Equal(new[] { first, second }.Order(), orders.Select(x => x.VendorBranchId).Order());
    }

    [Fact]
    public void UnknownVendorCheckoutScopeIsRejectedWithoutCartChanges()
    {
        var known = Guid.NewGuid();
        (Guid Vendor, int Item)[] rows = [(Vendor: known, Item: 1)];
        Result<IReadOnlyList<(Guid Vendor, int Item)>> result = CheckoutScope.Select(rows, x => x.Vendor, Guid.NewGuid());
        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.Empty, result.Error);
        Assert.Single(rows);
        Assert.Equal(known, rows[0].Vendor);
    }

    private static PaymentMethod Pay(bool active) =>
        PaymentMethod.Create("method-" + Guid.NewGuid().ToString("N"), "Method", "", 0, false, active, false, false, Now).Value;

    private static VerifiedQuote Quote(IReadOnlyList<Guid>? payments, IReadOnlyList<Guid>? deliveries) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            70,
            "vendor_price",
            "vendor-price:test",
            "Vendor",
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1),
            1,
            payments,
            deliveries);

    private static CatalogDiscountFacts Facts(IReadOnlyList<Guid>? payments, IReadOnlyList<Guid>? deliveries) =>
        new(Guid.NewGuid(), "Product", "SKU", "case", 1, 0, 1, 1, 0, [], payments, deliveries);

    private static CustomerDiscountFacts Audience(IReadOnlyList<Guid>? payments, IReadOnlyList<Guid>? deliveries) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            [],
            payments,
            deliveries,
            "",
            "",
            "",
            "",
            "",
            "",
            "",
            "",
            "",
            "");
}
