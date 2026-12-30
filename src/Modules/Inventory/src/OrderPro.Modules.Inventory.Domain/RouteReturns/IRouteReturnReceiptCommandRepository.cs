namespace OrderPro.Modules.Inventory.Domain.RouteReturns;

public interface IRouteReturnReceiptCommandRepository : IGenericCommandRepository<RouteReturnReceipt, Guid>
{
    Task<RouteReturnReceipt?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<decimal> GetReturnedQuantityAsync(
        Guid reservationId,
        Guid originalLotId,
        CancellationToken cancellationToken = default);

}
