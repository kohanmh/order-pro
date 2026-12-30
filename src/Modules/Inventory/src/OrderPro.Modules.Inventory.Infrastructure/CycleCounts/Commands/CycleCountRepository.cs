using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class CycleCountRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<CycleCount, Guid, InventoryDbContext>(session), ICycleCountCommandRepository
{
    public override async Task<CycleCount?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<CycleCount>(x => x.Id == id, cancellationToken);

    public async Task<CycleCount?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Lines, cancellationToken);


    public void SetOriginalRowVersion(CycleCount cycleCount, byte[] rowVersion) =>
        SetOriginalValue(cycleCount, x => x.RowVersion, rowVersion);
}
