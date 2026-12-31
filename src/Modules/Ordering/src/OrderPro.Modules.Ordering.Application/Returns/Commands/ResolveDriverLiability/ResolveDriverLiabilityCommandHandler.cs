using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.ResolveDriverLiability;

internal sealed class ResolveDriverLiabilityCommandHandler(
    IDriverLiabilityCommandRepository liabilities,
    IBusinessIdempotency<OrderingWriteModule> operations,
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
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                DriverLiability? value = await liabilities.GetByIdAsync(request.LiabilityId, ct);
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

                claim(value.Id);
                Result save = await unitOfWork.SaveAsync(
                    ReturnErrors.ConcurrencyConflict,
                    ReturnErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<DriverLiabilityResponse>(save.Error)
                    : ReturnMaps.Liability(value, false);
            },
            ReplayAsync, ReturnErrors.ConcurrencyConflict, ReturnErrors.Conflict, cancellationToken);

        async Task<Result<DriverLiabilityResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            DriverLiability? replayed = await liabilities.GetByIdAsync(request.LiabilityId, ct);
            return replayed is null
                ? Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityNotFound(request.LiabilityId))
                : ReturnMaps.Liability(replayed, true);
        }
    }
}
