using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockTransferRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<StockTransfer, Guid, InventoryDbContext>(session), IStockTransferCommandRepository
{
    public override async Task<StockTransfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<StockTransfer>(x => x.Id == id, cancellationToken);

    public async Task<StockTransfer?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Lines, cancellationToken);


    public void SetOriginalRowVersion(StockTransfer transfer, byte[] rowVersion) =>
        SetOriginalValue(transfer, x => x.RowVersion, rowVersion);
}
