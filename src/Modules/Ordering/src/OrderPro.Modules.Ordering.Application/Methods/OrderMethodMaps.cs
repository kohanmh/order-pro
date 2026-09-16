using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods;

internal static class OrderMethodMaps
{
    public static OrderMethodResponse Payment(PaymentMethod method, bool replayed) =>
        new(
            method.Id,
            "payment",
            method.Code,
            method.Name,
            method.Description,
            method.SortOrder,
            method.IsDefault,
            method.IsActive,
            method.UsesCustomerCredit,
            method.UsesWallet,
            RowVersionParser.ToBase64(method.RowVersion),
            replayed);

    public static OrderMethodResponse Delivery(DeliveryMethod method, bool replayed) =>
        new(
            method.Id,
            "delivery",
            method.Code,
            method.Name,
            method.Description,
            method.SortOrder,
            method.IsDefault,
            method.IsActive,
            false,
            false,
            RowVersionParser.ToBase64(method.RowVersion),
            replayed);
}
