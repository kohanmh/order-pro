namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockReservationLotAllocationCommandRepository : IGenericCommandRepository<StockReservationLotAllocation, Guid>
{
    Task<IReadOnlyList<StockReservationLotAllocation>> GetByReservationAsync(Guid reservationId, CancellationToken cancellationToken = default);
}
