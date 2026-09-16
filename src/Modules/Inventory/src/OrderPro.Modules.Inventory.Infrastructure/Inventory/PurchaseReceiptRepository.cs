using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class PurchaseReceiptRepository(InventoryDbContext context) : IPurchaseReceiptRepository
{
    public async Task<PurchaseReceipt?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.PurchaseReceipts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<PurchaseReceipt?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.PurchaseReceipts
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(PurchaseReceipt receipt) => context.PurchaseReceipts.Add(receipt);

    public void InsertLine(PurchaseReceiptLine line) => context.PurchaseReceiptLines.Add(line);

    public void SetOriginalRowVersion(PurchaseReceipt receipt, byte[] rowVersion) =>
        context.Entry(receipt).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
