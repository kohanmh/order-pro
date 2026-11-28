using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.ResolveDriverLiability;

internal sealed class ResolveDriverLiabilityCommandHandler(
    IDriverLiabilityRepository liabilities,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<ResolveDriverLiabilityCommand, DriverLiabilityResponse>
{
    public async Task<Result<DriverLiabilityResponse>> Handle(
        ResolveDriverLiabilityCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "resolve_liability",
            request.IdempotencyKey,
            new { id = request.LiabilityId, request.Waive },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<DriverLiabilityResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            DriverLiability? replayed = await liabilities.GetAsync(request.LiabilityId, cancellationToken);
            return replayed is null
                ? Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityNotFound(request.LiabilityId))
                : ReturnMaps.Liability(replayed, true);
        }

        DriverLiability? value = await liabilities.GetAsync(request.LiabilityId, cancellationToken);
        if (value is null)
        {
            return Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityNotFound(request.LiabilityId));
        }

        Result version = RowVersionParser.EnsureMatch(value.RowVersion, request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<DriverLiabilityResponse>(version.Error);
        }

        Result resolved = value.Resolve(request.Waive, request.ActorId, clock.UtcNow);
        if (resolved.IsFailure)
        {
            return Result.Failure<DriverLiabilityResponse>(resolved.Error);
        }

        OrderingIdempotency.Claim(operations, evaluated.Value, "resolve_liability", value.Id, clock.UtcNow);
        Result save = await unitOfWork.SaveAsync(
            ReturnErrors.ConcurrencyConflict,
            ReturnErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<DriverLiabilityResponse>(save.Error)
            : ReturnMaps.Liability(value, false);
    }
}
