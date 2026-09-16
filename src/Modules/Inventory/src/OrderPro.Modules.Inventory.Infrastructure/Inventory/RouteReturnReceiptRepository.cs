using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class RouteReturnReceiptRepository(InventoryDbContext context) : IRouteReturnReceiptRepository
{
    public async Task<RouteReturnReceipt?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await context.RouteReturnReceipts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public async Task<decimal> GetReturnedQuantityAsync(
        Guid reservationId,
        Guid originalLotId,
        CancellationToken cancellationToken = default) =>
        await context.RouteReturnReceipts
            .Where(x => x.ReservationId == reservationId && x.OriginalLotId == originalLotId)
            .SumAsync(x => (decimal?)(x.SellableQuantity + x.DamagedQuantity), cancellationToken) ?? 0;

    public void Insert(RouteReturnReceipt receipt) => context.RouteReturnReceipts.Add(receipt);
}
