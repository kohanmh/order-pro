

namespace OrderPro.Modules.Ordering.Domain.DeliveryMethods;

public interface IDeliveryMethodRepository
{
    Task<DeliveryMethod?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default);

    void Insert(DeliveryMethod method);
}
