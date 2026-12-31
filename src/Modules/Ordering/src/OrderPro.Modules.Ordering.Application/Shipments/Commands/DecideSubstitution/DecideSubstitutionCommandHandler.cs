using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.DecideSubstitution;

internal sealed class DecideSubstitutionCommandHandler(
    IProductSubstitutionCommandRepository substitutions,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<DecideSubstitutionCommand, ProductSubstitutionResponse>
{
    public async Task<Result<ProductSubstitutionResponse>> Handle(
        DecideSubstitutionCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "decide_substitution",
            request.IdempotencyKey,
            new { id = request.SubstitutionId, request.Accept },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<ProductSubstitutionResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                ProductSubstitution? value = await substitutions.GetByIdAsync(request.SubstitutionId, ct);
                if (value is null)
                {
                    return Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(request.SubstitutionId));
                }

                Result decided = value.Decide(request.Accept, request.ActorId, clock.UtcNow);
                if (decided.IsFailure)
                {
                    return Result.Failure<ProductSubstitutionResponse>(decided.Error);
                }

                claim(value.Id);
                Result save = await unitOfWork.SaveAsync(
                    ShipmentErrors.ConcurrencyConflict,
                    ShipmentErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<ProductSubstitutionResponse>(save.Error)
                    : ShipmentMaps.Substitution(value);
            },
            ReplayAsync, ShipmentErrors.ConcurrencyConflict, ShipmentErrors.Conflict, cancellationToken);

        async Task<Result<ProductSubstitutionResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            ProductSubstitution? replayed = await substitutions.GetByIdAsync(request.SubstitutionId, ct);
            return replayed is null
                ? Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(request.SubstitutionId))
                : ShipmentMaps.Substitution(replayed);
        }
    }
}
