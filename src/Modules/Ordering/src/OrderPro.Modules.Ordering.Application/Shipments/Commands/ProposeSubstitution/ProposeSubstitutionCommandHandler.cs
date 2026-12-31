using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.ProposeSubstitution;

internal sealed class ProposeSubstitutionCommandHandler(
    IProductSubstitutionCommandRepository substitutions,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IOrderCommandRepository orders,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<ProposeSubstitutionCommand, ProductSubstitutionResponse>
{
    public async Task<Result<ProductSubstitutionResponse>> Handle(
        ProposeSubstitutionCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "propose_substitution",
            request.IdempotencyKey,
            new
            {
                request.OrderLineId,
                request.SubstituteProductId,
                request.Quantity,
                request.UnitPriceMinorUnits,
                Reason = (request.Reason ?? string.Empty).Trim()
            },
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
                if (!await orders.OrderLineExistsAsync(request.OrderLineId, ct))
                {
                    return Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.LineNotFound);
                }

                Result<ProductSubstitution> proposed = ProductSubstitution.Propose(
                    request.OrderLineId,
                    request.SubstituteProductId,
                    request.Quantity,
                    request.UnitPriceMinorUnits,
                    request.Reason ?? string.Empty,
                    clock.UtcNow);
                if (proposed.IsFailure)
                {
                    return Result.Failure<ProductSubstitutionResponse>(proposed.Error);
                }

                ProductSubstitution value = proposed.Value;
                substitutions.Add(value);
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
            ProductSubstitution? replayed = await substitutions.GetByIdAsync(replayId, ct);
            return replayed is null
                ? Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(replayId))
                : ShipmentMaps.Substitution(replayed);
        }
    }

}
