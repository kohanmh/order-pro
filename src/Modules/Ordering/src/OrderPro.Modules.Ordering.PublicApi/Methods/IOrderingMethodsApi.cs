using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

public interface IOrderingMethodsApi
{
    Task<Result<IReadOnlyList<Guid>>> GetActiveMethodIdsAsync(
        string kind, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    /// <summary>
    /// In-process payment method name lookup (same catalog as HTTP GET /ordering/admin/methods/payment).
    /// Failures return an empty map so callers can soft-fail display fields.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    /// <summary>
    /// In-process delivery method name lookup (same catalog as HTTP GET /ordering/admin/methods/delivery).
    /// Failures return an empty map so callers can soft-fail display fields.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

}
