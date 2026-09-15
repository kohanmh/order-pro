using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class CycleCountRepository(InventoryDbContext context) : ICycleCountRepository
{
    public async Task<CycleCount?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CycleCounts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<CycleCount?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CycleCounts
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(CycleCount cycleCount) => context.CycleCounts.Add(cycleCount);

    public void InsertLine(CycleCountLine line) => context.CycleCountLines.Add(line);

    public void SetOriginalRowVersion(CycleCount cycleCount, byte[] rowVersion) =>
        context.Entry(cycleCount).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
