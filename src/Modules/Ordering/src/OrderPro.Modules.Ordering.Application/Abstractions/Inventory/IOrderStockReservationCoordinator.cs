using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

public interface IOrderStockReservationCoordinator
{
    bool IsDistributorAtomicReservationEnabled { get; }

    Task<Result> ReserveAsync(
        Order order,
        IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders,
        CancellationToken cancellationToken);

    Task<Result> CancelBeforeDispatchAsync(
        Guid orderId,
        Guid? vendorOrderId,
        string reasonCode,
        string idempotencyKey,
        CancellationToken cancellationToken);

    Task<Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken);

    Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken);
}
