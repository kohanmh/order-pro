using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Checkout;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

internal sealed class GetNeighbourhoodBasketQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetNeighbourhoodBasketQuery, IReadOnlyList<TypicalBasketLineResponse>>
{
    public async Task<Result<IReadOnlyList<TypicalBasketLineResponse>>> Handle(
        GetNeighbourhoodBasketQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty
            || request.CustomerId == Guid.Empty
            || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLineResponse>>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (10000)
                l.ProductId,
                l.Quantity,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            INNER JOIN [ordering].OrderLines AS l ON l.OrderId = o.Id
            WHERE o.UserId = @ActorUserId
              AND o.CustomerId = @CustomerId
              AND o.StoreId <> @StoreId
              AND o.Status NOT IN (0, 8, 9) -- exclude Draft, Cancelled, Rejected
            ORDER BY o.CreatedAtUtc DESC;
            """;

        List<HistoryRow> history = (await connection.QueryAsync<HistoryRow>(
            new CommandDefinition(sql, request, cancellationToken: cancellationToken))).AsList();
        Result<IReadOnlyList<TypicalBasketLine>> calculated = TypicalBasketCalculator.Calculate(
            history.Select(row => new HistoricalOrderLine(
                row.ProductId,
                row.Quantity,
                DateOnly.FromDateTime(row.CreatedAtUtc))));
        if (calculated.IsFailure)
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLineResponse>>(calculated.Error);
        }

        return calculated.Value
            .Select(row => new TypicalBasketLineResponse(
                row.ProductId,
                row.Quantity,
                row.SeenIn,
                row.OccasionCount))
            .ToArray();
    }

    private sealed record HistoryRow(Guid ProductId, int Quantity, DateTime CreatedAtUtc);
}
