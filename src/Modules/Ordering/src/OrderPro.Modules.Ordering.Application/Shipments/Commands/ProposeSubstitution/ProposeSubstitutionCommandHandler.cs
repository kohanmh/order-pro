using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.ProposeSubstitution;

internal sealed class ProposeSubstitutionCommandHandler(
    IProductSubstitutionRepository substitutions,
    IRoutingOperationRepository operations,
    IDbConnectionFactory dbConnectionFactory,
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
            ProductSubstitution? replayed = await substitutions.GetAsync(evaluated.Value.ResourceId, cancellationToken);
            return replayed is null
                ? Result.Failure<ProductSubstitutionResponse>(ShipmentErrors.SubstitutionNotFound(evaluated.Value.ResourceId))
                : ShipmentMaps.Substitution(replayed);
        }

        if (!await OrderLineExistsAsync(request.OrderLineId, cancellationToken))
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
        substitutions.Insert(value);
        OrderingIdempotency.Claim(operations, evaluated.Value, "propose_substitution", value.Id, clock.UtcNow);

        Result save = await unitOfWork.SaveAsync(
            ShipmentErrors.ConcurrencyConflict,
            ShipmentErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ProductSubstitutionResponse>(save.Error)
            : ShipmentMaps.Substitution(value);
    }

    private async Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (1) 1
            FROM [ordering].OrderLines AS l
            INNER JOIN [ordering].Orders AS o ON o.Id = l.OrderId
            WHERE l.Id = @OrderLineId;
            """;

        int? exists = await connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(sql, new { OrderLineId = orderLineId }, cancellationToken: cancellationToken));
        return exists.HasValue;
    }
}
