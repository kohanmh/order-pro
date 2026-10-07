namespace OrderPro.Modules.Pricing.Application.Abstractions.Ordering;

public interface IOrderMethodLookupClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}
