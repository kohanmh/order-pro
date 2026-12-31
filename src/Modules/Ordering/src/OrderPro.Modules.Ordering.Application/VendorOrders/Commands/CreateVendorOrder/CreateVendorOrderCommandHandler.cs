using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.CreateVendorOrder;

internal sealed class CreateVendorOrderCommandHandler(
    IOrderCommandRepository orders,
    IPaymentMethodCommandRepository payments,
    IDeliveryMethodCommandRepository deliveries,
    IVendorOrderCommandRepository vendorOrders,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateVendorOrderCommand, VendorOrderResponse>
{
    public async Task<Result<VendorOrderResponse>> Handle(
        CreateVendorOrderCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "vendor-order-create",
            request.IdempotencyKey,
            new
            {
                request.OrderId,
                request.VendorBranchId,
                request.PaymentMethodId,
                request.DeliveryMethodId,
                request.SubtotalMinorUnits,
                Notes = request.Notes ?? string.Empty
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<VendorOrderResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                if (!await orders.ExistsAsync(request.OrderId, ct))
                {
                    return Result.Failure<VendorOrderResponse>(VendorOrderErrors.OrderNotFound);
                }

                PaymentMethod? payment = await payments.GetByIdAsync(request.PaymentMethodId, ct);
                DeliveryMethod? delivery = await deliveries.GetByIdAsync(request.DeliveryMethodId, ct);
                if (payment is null || !payment.IsActive || delivery is null || !delivery.IsActive)
                {
                    return Result.Failure<VendorOrderResponse>(VendorOrderErrors.MethodNotFound);
                }

                Result<VendorOrder> created = VendorOrder.Create(
                    request.OrderId,
                    request.VendorBranchId,
                    request.PaymentMethodId,
                    request.DeliveryMethodId,
                    request.SubtotalMinorUnits,
                    request.Notes ?? string.Empty,
                    clock.UtcNow);
                if (created.IsFailure)
                {
                    return Result.Failure<VendorOrderResponse>(created.Error);
                }

                VendorOrder vendorOrder = created.Value;
                vendorOrders.Add(vendorOrder);
                claim(vendorOrder.Id);

                Result save = await unitOfWork.SaveAsync(
                    VendorOrderErrors.ConcurrencyConflict,
                    VendorOrderErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<VendorOrderResponse>(save.Error)
                    : VendorOrderMaps.Map(vendorOrder, false);
            },
            ReplayAsync, VendorOrderErrors.ConcurrencyConflict, VendorOrderErrors.Conflict, cancellationToken);

        async Task<Result<VendorOrderResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            VendorOrder? replayed = await vendorOrders.GetByIdAsync(replayId, ct);
            return replayed is null
                ? Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(replayId))
                : VendorOrderMaps.Map(replayed, true);
        }
    }
}
