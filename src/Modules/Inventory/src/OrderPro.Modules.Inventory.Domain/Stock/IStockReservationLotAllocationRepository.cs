namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockReservationLotAllocationRepository
{
    Task<IReadOnlyList<StockReservationLotAllocation>> GetByReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);

    void Insert(StockReservationLotAllocation allocation);
}
