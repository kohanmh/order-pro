using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.ChangeDeliverySlotCapacity;

internal sealed class ChangeDeliverySlotCapacityCommandHandler(
    IDeliverySlotCommandRepository slots,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeDeliverySlotCapacityCommand, DeliverySlotResponse>
{
    public Task<Result<DeliverySlotResponse>> Handle(
        ChangeDeliverySlotCapacityCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliverySlotResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new { id = request.Id, request.CapacityOrders });
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "slot_capacity",
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<DeliverySlotResponse>(decision.Error);
                }

                DeliverySlot? slot = await slots.GetByIdAsync(request.Id, token);
                if (slot is null)
                {
                    return Result.Failure<DeliverySlotResponse>(RoutingErrors.SlotNotFound(request.Id));
                }

                if (decision.ShouldReplay)
                {
                    return RoutingMaps.Slot(slot, true);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        Result version = RowVersionParser.EnsureMatch(slot.RowVersion, request.RowVersion);
                        if (version.IsFailure)
                        {
                            return Result.Failure<DeliverySlotResponse>(version.Error);
                        }

                        Result updated = slot.UpdateCapacity(request.CapacityOrders);
                        if (updated.IsFailure)
                        {
                            return Result.Failure<DeliverySlotResponse>(updated.Error);
                        }

                        claim(request.Id);
                        return RoutingMaps.Slot(slot, false);
                    },
                    (replayId, ct) => Task.FromResult<Result<DeliverySlotResponse>>(RoutingMaps.Slot(slot, true)), token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
