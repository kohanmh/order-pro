using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;

internal sealed class ApplyDistributorTransferStatusCommandHandler(
    IOrderCommandRepository orders,
    IVendorOrderCommandRepository vendorOrders,
    IDistributorVendorOrderStatusRepository statuses,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IBusinessIdempotency<OrderingWriteModule> idempotency) : ICommandHandler<ApplyDistributorTransferStatusCommand>
{
    public Task<Result> Handle(ApplyDistributorTransferStatusCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSingleFlushSerializableAsync(ct => idempotency.ExecuteAsync(
            OrderingIdempotency.DistributorTransferReceipt(request.EventId),
            token => ApplyAsync(request, token), ct),
            OrderErrors.ConcurrencyConflict, OrderErrors.Conflict, cancellationToken);

    private async Task<Result> ApplyAsync(ApplyDistributorTransferStatusCommand request, CancellationToken ct)
    {
        // Historical EventId-only receipts remain readable; all new receipts use BuildingBlocks.
        if (await statuses.HasProcessedEventAsync(request.EventId, ct))
        {
            return Result.Success();
        }

        DateTime now = clock.UtcNow;
        string compensation = request.RejectVendorOrder
            ? "FinancialCompensationPending"
            : "None";

        DistributorVendorOrderStatus? current = await statuses.GetByIdAsync(request.VendorOrderId, ct);
        if (current is null)
        {
            statuses.Add(DistributorVendorOrderStatus.Create(
                request.VendorOrderId,
                request.OrderId,
                request.VendorBranchId,
                request.TransferState,
                request.ExternalOrderId,
                request.ExternalInvoiceId,
                request.ExternalInvoiceNumber,
                request.ExternalStatusCode,
                compensation,
                now));
        }
        else
        {
            current.Apply(
                request.TransferState,
                request.ExternalOrderId,
                request.ExternalInvoiceId,
                request.ExternalInvoiceNumber,
                request.ExternalStatusCode,
                compensation,
                now);
        }

        if (request.RejectVendorOrder)
        {
            VendorOrder? vendorOrder = await vendorOrders.GetByIdAsync(request.VendorOrderId, ct);
            if (vendorOrder is not null && vendorOrder.Status is not VendorOrderStatus.Rejected and not VendorOrderStatus.Cancelled)
            {
                Result rejected = vendorOrder.Transition("reject", now);
                if (rejected.IsFailure && vendorOrder.Status == VendorOrderStatus.Pending)
                {
                    return rejected;
                }
            }

            IReadOnlyList<VendorOrder> siblings = await vendorOrders.ListAsync(request.OrderId, null, null, ct);
            bool allRejected = siblings.Count > 0
                && siblings.All(item =>
                    item.Id == request.VendorOrderId
                    || item.Status is VendorOrderStatus.Rejected or VendorOrderStatus.Cancelled);
            if (allRejected)
            {
                Order? order = await orders.GetByIdAsync(request.OrderId, ct);
                if (order is not null && order.Status != OrderStatus.Rejected)
                {
                    OrderStatus from = order.Status;
                    Result transitioned = order.Transition(OrderStatus.Rejected);
                    if (transitioned.IsSuccess)
                    {
                        order.RecordHistory(OrderStatusHistory.Create(
                            order.Id,
                            from,
                            OrderStatus.Rejected,
                            Guid.Empty,
                            "distributor-reject:" + request.VendorOrderId.ToString("N"),
                            now));
                    }
                }
            }
        }


        return Result.Success();
    }
}
