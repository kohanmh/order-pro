using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CheckoutAvailableMethodsTests
{
    private static readonly DateTime Now = new(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Vendor_dedicated_delivery_hides_global_default()
    {
        DeliveryMethod global = Delivery("courier", isDefault: true);
        DeliveryMethod dedicated = Delivery("vendor-van");
        IReadOnlyList<DeliveryMethod> available = CheckoutAvailableMethods.Deliveries(
            [global, dedicated],
            Audience(),
            [Facts()],
            [Quote(payments: null, deliveries: [dedicated.Id])]);

        Assert.Equal(dedicated.Id, Assert.Single(available).Id);
    }

    [Fact]
    public void Coerce_replaces_unsupported_request_with_first_allowed()
    {
        var allowed = Guid.NewGuid();
        Guid? coerced = CheckoutAvailableMethods.Coerce(Guid.NewGuid(), [allowed, Guid.NewGuid()]);
        Assert.Equal(allowed, coerced);
    }

    [Fact]
    public void Unrestricted_vendor_keeps_all_active_methods()
    {
        PaymentMethod cash = Pay("cash", isDefault: true);
        PaymentMethod credit = Pay("credit");
        IReadOnlyList<PaymentMethod> available = CheckoutAvailableMethods.Payments(
            [cash, credit],
            Audience(),
            [Facts()],
            [Quote(payments: null, deliveries: null)]);

        Assert.Equal([cash.Id, credit.Id], available.Select(x => x.Id).ToArray());
    }

    private static PaymentMethod Pay(string code, bool isDefault = false) =>
        PaymentMethod.Create(code, code, "", 0, isDefault, true, false, false, Now).Value;

    private static DeliveryMethod Delivery(string code, bool isDefault = false) =>
        DeliveryMethod.Create(code, code, "", 0, isDefault, true, Now).Value;

    private static CustomerDiscountFacts Audience(
        IReadOnlyList<Guid>? payments = null,
        IReadOnlyList<Guid>? deliveries = null) =>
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

    private static CatalogDiscountFacts Facts(
        IReadOnlyList<Guid>? payments = null,
        IReadOnlyList<Guid>? deliveries = null) =>
        new(
            Guid.NewGuid(),
            "p",
            "sku",
            "u",
            1,
            10,
            1,
            1,
            0m,
            [],
            payments,
            deliveries);

    private static VerifiedQuote Quote(
        IReadOnlyList<Guid>? payments,
        IReadOnlyList<Guid>? deliveries) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1m,
            1m,
            "list",
            "ref",
            "vendor",
            "IRR",
            Now,
            Now,
            null,
            1,
            payments,
            deliveries);
}
