namespace OrderPro.Modules.Inventory.Domain.RouteReturns;

public interface IRouteReturnReceiptRepository
{
    Task<RouteReturnReceipt?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<decimal> GetReturnedQuantityAsync(
        Guid reservationId,
        Guid originalLotId,
        CancellationToken cancellationToken = default);

    void Insert(RouteReturnReceipt receipt);
}
