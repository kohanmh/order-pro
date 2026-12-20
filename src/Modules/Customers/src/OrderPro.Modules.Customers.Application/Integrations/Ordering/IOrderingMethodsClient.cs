namespace OrderPro.Modules.Customers.Application.Integrations.Ordering;

public interface IOrderingMethodsClient
{
    Task<OrderingMethodValidationResult> ValidateAsync(
        IReadOnlyCollection<Guid> paymentMethodIds,
        IReadOnlyCollection<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default);
}
