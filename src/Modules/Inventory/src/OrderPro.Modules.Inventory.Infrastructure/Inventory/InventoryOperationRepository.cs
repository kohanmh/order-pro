using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class InventoryOperationRepository(InventoryDbContext context) : IInventoryOperationRepository
{
    public async Task<InventoryOperation?> GetAsync(
        string operation,
        string key,
        CancellationToken cancellationToken = default) =>
        await context.InventoryOperations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Operation == operation && x.IdempotencyKey == key, cancellationToken);

    public void Insert(InventoryOperation operation) => context.InventoryOperations.Add(operation);
}
