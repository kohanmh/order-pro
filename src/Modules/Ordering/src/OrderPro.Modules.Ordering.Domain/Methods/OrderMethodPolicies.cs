using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;

namespace OrderPro.Modules.Ordering.Domain.Methods;

public sealed class ActiveOrderMethodSnapshot
{
    private readonly PaymentMethod[] _payments;
    private readonly DeliveryMethod[] _deliveries;

    public ActiveOrderMethodSnapshot(IEnumerable<PaymentMethod> payments, IEnumerable<DeliveryMethod> deliveries)
    {
        _payments = payments.Where(x => x.IsActive).OrderByDescending(x => x.IsDefault).ThenBy(x => x.SortOrder).ToArray();
        _deliveries = deliveries.Where(x => x.IsActive).OrderByDescending(x => x.IsDefault).ThenBy(x => x.SortOrder).ToArray();
    }

    public IReadOnlyList<PaymentMethod> Payments => _payments;
    public IReadOnlyList<DeliveryMethod> Deliveries => _deliveries;

    public IReadOnlyList<PaymentMethod> RestrictPayments(IReadOnlySet<Guid>? allowedMethodIds) =>
        allowedMethodIds is null || allowedMethodIds.Count == 0
            ? _payments
            : _payments.Where(x => allowedMethodIds.Contains(x.Id)).ToArray();

    public IReadOnlyList<DeliveryMethod> RestrictDeliveries(IReadOnlySet<Guid>? allowedMethodIds) =>
        allowedMethodIds is null || allowedMethodIds.Count == 0
            ? _deliveries
            : _deliveries.Where(x => allowedMethodIds.Contains(x.Id)).ToArray();
}

public static class FulfillmentMethodIntersectionPolicy
{
    public static IReadOnlySet<Guid> Intersect(IEnumerable<Guid> active, IEnumerable<IReadOnlySet<Guid>?> restrictions)
    {
        var result = active.ToHashSet();
        foreach (IReadOnlySet<Guid>? restriction in restrictions)
        {
            if (restriction is not null)
            {
                result.IntersectWith(restriction);
            }
        }

        return result;
    }
}

public static class OrderMethodDefaultPolicy
{
    public static void ReplacePayments(IEnumerable<PaymentMethod> methods, PaymentMethod replacement, DateTime now)
    {
        foreach (PaymentMethod method in methods)
        {
            if (method.Id != replacement.Id && method.IsDefault)
            {
                method.Configure(method.Name, method.Description, method.SortOrder, false, method.IsActive, now);
            }
        }

        replacement.Configure(replacement.Name, replacement.Description, replacement.SortOrder, true, true, now);
    }

    public static void ReplaceDeliveries(IEnumerable<DeliveryMethod> methods, DeliveryMethod replacement, DateTime now)
    {
        foreach (DeliveryMethod method in methods)
        {
            if (method.Id != replacement.Id && method.IsDefault)
            {
                method.Configure(method.Name, method.Description, method.SortOrder, false, method.IsActive, now);
            }
        }

        replacement.Configure(replacement.Name, replacement.Description, replacement.SortOrder, true, true, now);
    }
}
