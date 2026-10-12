namespace OrderPro.Modules.Customers.Application.Abstractions.Ordering;

public interface IOrderingMethodsClient
{
    Task<OrderingMethodValidationResult> ValidateAsync(
        IReadOnlyCollection<Guid> paymentMethodIds,
        IReadOnlyCollection<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default);
}

public sealed record OrderingMethodValidationResult(
    bool Succeeded,
    bool PaymentValid,
    bool DeliveryValid);
