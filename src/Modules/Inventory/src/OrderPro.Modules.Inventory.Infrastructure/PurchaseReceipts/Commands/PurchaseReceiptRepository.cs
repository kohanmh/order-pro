using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class PurchaseReceiptRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<PurchaseReceipt, Guid, InventoryDbContext>(session), IPurchaseReceiptCommandRepository
{
    public override async Task<PurchaseReceipt?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<PurchaseReceipt>(x => x.Id == id, cancellationToken);

    public async Task<PurchaseReceipt?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Lines, cancellationToken);


    public void InsertLine(PurchaseReceiptLine line) => AddRelated(line);

    public void SetOriginalRowVersion(PurchaseReceipt receipt, byte[] rowVersion) =>
        SetOriginalValue(receipt, x => x.RowVersion, rowVersion);
}
