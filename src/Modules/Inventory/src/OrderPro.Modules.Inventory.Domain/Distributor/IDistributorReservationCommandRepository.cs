using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Distributor;

public interface IDistributorReservationCommandRepository : IGenericCommandRepository<DistributorOrderReservation, Guid>
{
    Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken);
}