namespace OrderPro.Modules.Ordering.Domain.DeliveryMethods;

public interface IDeliveryMethodCommandRepository : IGenericCommandRepository<DeliveryMethod, Guid>
{
    Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default);

}
