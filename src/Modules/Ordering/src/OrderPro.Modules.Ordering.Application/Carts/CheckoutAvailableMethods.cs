using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CheckoutAvailableMethods
{
    public static IReadOnlyList<PaymentMethod> Payments(
        IReadOnlyList<PaymentMethod> methods,
        CustomerDiscountFacts audience,
        IEnumerable<CatalogDiscountFacts> facts,
        IEnumerable<VerifiedQuote> quotes)
    {
        IReadOnlySet<Guid> allowed = FulfillmentMethodIntersectionPolicy.Intersect(
            methods.Where(x => x.IsActive).Select(x => x.Id),
            Restrictions(
                audience.AllowedPaymentMethodIds,
                facts.Select(x => x.AllowedPaymentMethodIds),
                quotes.Select(x => x.SupportedPaymentMethodIds)));
        return
        [
            .. methods
                .Where(x => x.IsActive && allowed.Contains(x.Id))
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
        ];
    }

    public static IReadOnlyList<DeliveryMethod> Deliveries(
        IReadOnlyList<DeliveryMethod> methods,
        CustomerDiscountFacts audience,
        IEnumerable<CatalogDiscountFacts> facts,
        IEnumerable<VerifiedQuote> quotes)
    {
        IReadOnlySet<Guid> allowed = FulfillmentMethodIntersectionPolicy.Intersect(
            methods.Where(x => x.IsActive).Select(x => x.Id),
            Restrictions(
                audience.AllowedDeliveryMethodIds,
                facts.Select(x => x.AllowedDeliveryMethodIds),
                quotes.Select(x => x.SupportedDeliveryMethodIds)));
        return
        [
            .. methods
                .Where(x => x.IsActive && allowed.Contains(x.Id))
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
        ];
    }

    public static Guid? Coerce(Guid? requested, IReadOnlyList<Guid> allowed)
    {
        if (allowed.Count == 0)
        {
            return null;
        }

        if (requested is Guid id && id != Guid.Empty && allowed.Contains(id))
        {
            return id;
        }

        return allowed[0];
    }

    private static IEnumerable<IReadOnlySet<Guid>?> Restrictions(
        IReadOnlyList<Guid>? audience,
        IEnumerable<IReadOnlyList<Guid>?> products,
        IEnumerable<IReadOnlyList<Guid>?> vendors)
    {
        yield return Closed(audience);
        foreach (IReadOnlyList<Guid>? layer in products)
        {
            yield return Closed(layer);
        }

        foreach (IReadOnlyList<Guid>? layer in vendors)
        {
            yield return Closed(layer);
        }
    }

    private static HashSet<Guid>? Closed(IReadOnlyList<Guid>? ids) =>
        ids is null ? null : [.. ids];
}
