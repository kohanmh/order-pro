using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliverySlot;

internal sealed class CreateDeliverySlotCommandHandler(
    IDeliverySlotCommandRepository slots,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateDeliverySlotCommand, DeliverySlotResponse>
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
                    DeliverySlot? replayed = await slots.GetByIdAsync(decision.ResourceId, token);
                    return replayed is null
                        ? Result.Failure<DeliverySlotResponse>(RoutingErrors.SlotNotFound(decision.ResourceId))
                        : RoutingMaps.Slot(replayed, true);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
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

                        slots.Add(created.Value);

                        claim(created.Value.Id);

                        return RoutingMaps.Slot(created.Value, false);
                    },
                    async (replayId, ct) =>
                    {
                        DeliverySlot? replayed = await slots.GetByIdAsync(replayId, ct);
                        return replayed is null
                            ? Result.Failure<DeliverySlotResponse>(RoutingErrors.SlotNotFound(replayId))
                            : RoutingMaps.Slot(replayed, true);
                    }, token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
