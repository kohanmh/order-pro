using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliverySlot;

internal sealed class CreateDeliverySlotCommandHandler(
    IDeliverySlotRepository slots,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateDeliverySlotCommand, DeliverySlotResponse>
{
    public Task<Result<DeliverySlotResponse>> Handle(
        CreateDeliverySlotCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliverySlotResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    request.VendorBranchId,
                    request.ServiceDate,
                    request.StartsAt,
                    request.EndsAt,
                    request.CapacityOrders
                });

                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "create_slot",
                    key.Value,
                    fingerprint,
                    token);

                if (decision.Error is not null)
                {
                    return Result.Failure<DeliverySlotResponse>(decision.Error);
                }

                if (decision.ShouldReplay)
                {
                    DeliverySlot? replayed = await slots.GetAsync(decision.ResourceId, token);
                    return replayed is null
                        ? Result.Failure<DeliverySlotResponse>(RoutingErrors.SlotNotFound(decision.ResourceId))
                        : RoutingMaps.Slot(replayed, true);
                }

                Result<DeliverySlot> created = DeliverySlot.Create(
                    request.VendorBranchId,
                    request.ServiceDate,
                    request.StartsAt,
                    request.EndsAt,
                    request.CapacityOrders);

                if (created.IsFailure)
                {
                    return Result.Failure<DeliverySlotResponse>(created.Error);
                }

                slots.Insert(created.Value);

                operations.Insert(RoutingOperation.Create(
                    "create_slot",
                    key.Value,
                    fingerprint,
                    created.Value.Id,
                    clock.UtcNow));

                return RoutingMaps.Slot(created.Value, false);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
