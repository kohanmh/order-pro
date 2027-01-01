using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Distributor;

public interface IDistributorTransferEventCommandRepository : IGenericCommandRepository<DistributorTransferEvent, Guid>
{
    Task<DistributorTransferEvent?> ClaimNextAsync(DateTime now, CancellationToken cancellationToken);
    Task<DistributorTransferEvent?> ClaimByIdAsync(Guid id, CancellationToken cancellationToken);
}