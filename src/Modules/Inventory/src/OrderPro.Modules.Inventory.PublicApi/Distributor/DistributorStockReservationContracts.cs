
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record DistributorOrderStockLine(
    Guid OrderLineId,
    Guid ProductId,
    Guid VendorProductId,
    int Quantity,
    bool IsGift);

public sealed record DistributorOrderStockGroup(
    Guid VendorOrderId,
    Guid VendorId,
    Guid VendorBranchId,
    IReadOnlyList<DistributorOrderStockLine> Lines);

public sealed record ReserveDistributorStockRequest(
    Guid OrderId,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<DistributorOrderStockGroup> Groups);

public sealed record CancelDistributorStockRequest(
    Guid OrderId,
    Guid? VendorOrderId,
    string ReasonCode,
    string IdempotencyKey);

public interface IDistributorStockReservationApi
{
    Task<Result> ReserveAsync(
        IModuleWriteTransaction transaction,
        ReserveDistributorStockRequest request,
        CancellationToken cancellationToken);

    Task<Result> CancelBeforeDispatchAsync(
        IModuleWriteTransaction transaction,
        CancelDistributorStockRequest request,
        CancellationToken cancellationToken);

    Task<Result> MarkReadyToSendAsync(
        IModuleWriteTransaction transaction,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<bool> HasDistributorReservationAsync(
        Guid orderId,
        CancellationToken cancellationToken);
}
