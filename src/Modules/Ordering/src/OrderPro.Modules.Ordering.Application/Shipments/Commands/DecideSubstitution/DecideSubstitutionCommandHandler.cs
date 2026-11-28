using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.DecideSubstitution;

internal sealed class DecideSubstitutionCommandHandler(
    IProductSubstitutionRepository substitutions,
    IRoutingOperationRepository operations,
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
            ProductSubstitution? replayed = await substitutions.GetAsync(request.SubstitutionId, cancellationToken);
            return replayed is null
                ? Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(request.SubstitutionId))
                : ShipmentMaps.Substitution(replayed);
        }

        ProductSubstitution? value = await substitutions.GetAsync(request.SubstitutionId, cancellationToken);
        if (value is null)
        {
            return Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(request.SubstitutionId));
        }

        Result decided = value.Decide(request.Accept, request.ActorId, clock.UtcNow);
        if (decided.IsFailure)
        {
            return Result.Failure<ProductSubstitutionResponse>(decided.Error);
        }

        OrderingIdempotency.Claim(operations, evaluated.Value, "decide_substitution", value.Id, clock.UtcNow);
        Result save = await unitOfWork.SaveAsync(
            ShipmentErrors.ConcurrencyConflict,
            ShipmentErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ProductSubstitutionResponse>(save.Error)
            : ShipmentMaps.Substitution(value);
    }
}
