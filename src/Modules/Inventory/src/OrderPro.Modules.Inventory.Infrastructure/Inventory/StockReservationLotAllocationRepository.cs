using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockReservationLotAllocationRepository(InventoryDbContext context)
    : IStockReservationLotAllocationRepository
{
    public async Task<IReadOnlyList<StockReservationLotAllocation>> GetByReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default) =>
        await context.StockReservationLotAllocations
            .Where(x => x.ReservationId == reservationId)
            .ToListAsync(cancellationToken);

    public void Insert(StockReservationLotAllocation allocation) =>
        context.StockReservationLotAllocations.Add(allocation);
}
