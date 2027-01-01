using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

internal sealed class DistributorTransferEventCommandRepository(CommandRepositoryContext<InventoryDbContext> context)
    : GenericCommandRepository<DistributorTransferEvent, Guid, InventoryDbContext>(context), IDistributorTransferEventCommandRepository
{
    public async Task<DistributorTransferEvent?> ClaimNextAsync(DateTime now, CancellationToken cancellationToken)
    {
        if (!await TryAcquireAggregateWriteLockAsync(cancellationToken))
        {
            return null;
        }
        return await FirstOrderedWhereAsync(x => x.ProcessedAtUtc == null &&
            (x.NextAttemptAtUtc == null || x.NextAttemptAtUtc <= now), x => x.OccurredAtUtc, x => x.Id, cancellationToken);
    }

    public async Task<DistributorTransferEvent?> ClaimByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await TryAcquireAggregateWriteLockAsync(cancellationToken))
        {
            return null;
        }
        return await GetByIdAsync(id, cancellationToken);
    }
}