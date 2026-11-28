using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CheckoutMethodResolver
{
    public static Result<Guid> ResolvePayment(IEnumerable<PaymentMethod> methods, Guid? requested)
    {
        if (!requested.HasValue || requested == Guid.Empty)
        {
            return Result.Failure<Guid>(OrderingErrors.PaymentMethodRequired);
        }

        PaymentMethod? method = methods.SingleOrDefault(x => x.Id == requested.Value && x.IsActive);
        return method is null
            ? Result.Failure<Guid>(OrderingErrors.PaymentMethodUnavailable)
            : method.Id;
    }

    public static Result<Guid> ResolveDelivery(IEnumerable<DeliveryMethod> methods, Guid? requested)
    {
        if (!requested.HasValue || requested == Guid.Empty)
        {
            return Result.Failure<Guid>(OrderingErrors.DeliveryMethodRequired);
        }

        DeliveryMethod? method = methods.SingleOrDefault(x => x.Id == requested.Value && x.IsActive);
        return method is null
            ? Result.Failure<Guid>(OrderingErrors.DeliveryMethodUnavailable)
            : method.Id;
    }
}
