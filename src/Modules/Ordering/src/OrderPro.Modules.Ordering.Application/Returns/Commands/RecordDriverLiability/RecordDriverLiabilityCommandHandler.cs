using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.RecordDriverLiability;

internal sealed class RecordDriverLiabilityCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IDriverLiabilityCommandRepository liabilities,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IOrderCommandRepository orders,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RecordDriverLiabilityCommand, DriverLiabilityResponse>
{
    public async Task<Result<DriverLiabilityResponse>> Handle(
        RecordDriverLiabilityCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Reason, true, out DriverLiabilityReason reason))
        {
            return Result.Failure<DriverLiabilityResponse>(ReturnErrors.InvalidRequest);
        }

        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "record_liability",
            request.IdempotencyKey,
            new
            {
                request.DriverId,
                request.RouteId,
                request.OrderLineId,
                request.ProductId,
                request.Quantity,
                request.UnitPriceMinorUnits,
                Reason = reason.ToString(),
                Note = (request.Note ?? string.Empty).Trim()
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<DriverLiabilityResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
                if (route is null || route.DriverId != request.DriverId)
                {
                    return Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityRouteMismatch);
                }

                if (!await orders.MatchesOrderPriceAsync(request.OrderLineId, request.ProductId, request.UnitPriceMinorUnits, ct))
                {
                    return Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityPriceMismatch);
                }

                Result<DriverLiability> recorded = DriverLiability.Record(
                    request.DriverId,
                    route.Id,
                    request.OrderLineId,
                    request.ProductId,
                    request.Quantity,
                    request.UnitPriceMinorUnits,
                    reason,
                    request.Note ?? string.Empty,
                    request.ActorId,
                    clock.UtcNow);
                if (recorded.IsFailure)
                {
                    return Result.Failure<DriverLiabilityResponse>(recorded.Error);
                }

                DriverLiability liability = recorded.Value;
                liabilities.Add(liability);
                claim(liability.Id);

                Result save = await unitOfWork.SaveAsync(
                    ReturnErrors.ConcurrencyConflict,
                    ReturnErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<DriverLiabilityResponse>(save.Error)
                    : ReturnMaps.Liability(liability, false);
            },
            ReplayAsync, ReturnErrors.ConcurrencyConflict, ReturnErrors.Conflict, cancellationToken);

        async Task<Result<DriverLiabilityResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            DriverLiability? replayed = await liabilities.GetByIdAsync(replayId, ct);
            return replayed is null
                ? Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityNotFound(replayId))
                : ReturnMaps.Liability(replayed, true);
        }
    }

}
