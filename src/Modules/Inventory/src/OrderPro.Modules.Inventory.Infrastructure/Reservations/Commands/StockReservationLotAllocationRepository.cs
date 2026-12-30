using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockReservationLotAllocationRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<StockReservationLotAllocation, Guid, InventoryDbContext>(session), IStockReservationLotAllocationCommandRepository
{
    public async Task<IReadOnlyList<StockReservationLotAllocation>> GetByReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.ReservationId == reservationId, cancellationToken);

    public void Insert(StockReservationLotAllocation allocation) =>
        Add(allocation);
}
