using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.CreateVendorOrder;

internal sealed class CreateVendorOrderCommandHandler(
    IOrderRepository orders,
    IPaymentMethodRepository payments,
    IDeliveryMethodRepository deliveries,
    IVendorOrderRepository vendorOrders,
    IRoutingOperationRepository operations,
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
            VendorOrder? replayed = await vendorOrders.GetAsync(evaluated.Value.ResourceId, cancellationToken);
            return replayed is null
                ? Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(evaluated.Value.ResourceId))
                : VendorOrderMaps.Map(replayed, true);
        }

        if (!await orders.ExistsAsync(request.OrderId, cancellationToken))
        {
            return Result.Failure<VendorOrderResponse>(VendorOrderErrors.OrderNotFound);
        }

        PaymentMethod? payment = await payments.GetAsync(request.PaymentMethodId, cancellationToken);
        DeliveryMethod? delivery = await deliveries.GetAsync(request.DeliveryMethodId, cancellationToken);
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
        vendorOrders.Insert(vendorOrder);
        OrderingIdempotency.Claim(operations, evaluated.Value, "vendor-order-create", vendorOrder.Id, clock.UtcNow);

        Result save = await unitOfWork.SaveAsync(
            VendorOrderErrors.ConcurrencyConflict,
            VendorOrderErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VendorOrderResponse>(save.Error)
            : VendorOrderMaps.Map(vendorOrder, false);
    }
}
