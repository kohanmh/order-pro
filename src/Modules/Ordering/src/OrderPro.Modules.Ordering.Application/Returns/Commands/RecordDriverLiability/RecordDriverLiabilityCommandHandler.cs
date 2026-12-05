using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.RecordDriverLiability;

internal sealed class RecordDriverLiabilityCommandHandler(
    IDeliveryRouteRepository routes,
    IDriverLiabilityRepository liabilities,
    IRoutingOperationRepository operations,
    IDbConnectionFactory dbConnectionFactory,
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
            DriverLiability? replayed = await liabilities.GetAsync(evaluated.Value.ResourceId, cancellationToken);
            return replayed is null
                ? Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityNotFound(evaluated.Value.ResourceId))
                : ReturnMaps.Liability(replayed, true);
        }

        DeliveryRoute? route = await routes.GetAsync(request.RouteId, cancellationToken);
        if (route is null || route.DriverId != request.DriverId)
        {
            return Result.Failure<DriverLiabilityResponse>(ReturnErrors.LiabilityRouteMismatch);
        }

        if (!await MatchesOrderPriceAsync(request, cancellationToken))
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
        liabilities.Insert(liability);
        OrderingIdempotency.Claim(operations, evaluated.Value, "record_liability", liability.Id, clock.UtcNow);

        Result save = await unitOfWork.SaveAsync(
            ReturnErrors.ConcurrencyConflict,
            ReturnErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<DriverLiabilityResponse>(save.Error)
            : ReturnMaps.Liability(liability, false);
    }

    private async Task<bool> MatchesOrderPriceAsync(
        RecordDriverLiabilityCommand request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (1) 1
            FROM [ordering].OrderLines AS l
            INNER JOIN [ordering].Orders AS o ON o.Id = l.OrderId
            WHERE l.Id = @OrderLineId
              AND l.ProductId = @ProductId
              AND l.UnitPriceMinorUnits = @UnitPriceMinorUnits;
            """;

        int? exists = await connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
            sql,
            new
            {
                request.OrderLineId,
                request.ProductId,
                request.UnitPriceMinorUnits
            }, cancellationToken: cancellationToken));

        return exists.HasValue;
    }
}
