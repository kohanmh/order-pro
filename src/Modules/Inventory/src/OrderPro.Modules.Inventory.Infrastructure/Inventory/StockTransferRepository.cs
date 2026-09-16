using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockTransferRepository(InventoryDbContext context) : IStockTransferRepository
{
    public async Task<StockTransfer?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.StockTransfers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<StockTransfer?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.StockTransfers
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(StockTransfer transfer) => context.StockTransfers.Add(transfer);

    public void InsertLine(StockTransferLine line) => context.StockTransferLines.Add(line);

    public void SetOriginalRowVersion(StockTransfer transfer, byte[] rowVersion) =>
        context.Entry(transfer).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
