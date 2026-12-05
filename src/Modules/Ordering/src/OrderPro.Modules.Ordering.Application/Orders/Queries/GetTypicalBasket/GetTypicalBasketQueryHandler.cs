using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Checkout;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

internal sealed class GetTypicalBasketQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetTypicalBasketQuery, IReadOnlyList<TypicalBasketLineResponse>>
{
    public async Task<Result<IReadOnlyList<TypicalBasketLineResponse>>> Handle(
        GetTypicalBasketQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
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
              AND (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId);
            """;

        List<HistoryRow> history = (await connection.QueryAsync<HistoryRow>(
            new CommandDefinition(sql,
            new { request.ActorUserId, request.CustomerId, request.StoreId }, cancellationToken: cancellationToken))).AsList();

        Result<IReadOnlyList<TypicalBasketLine>> calculated = TypicalBasketCalculator.Calculate(
            history.Select(x => new HistoricalOrderLine(
                x.ProductId,
                x.Quantity,
                DateOnly.FromDateTime(x.CreatedAtUtc))));

        if (calculated.IsFailure)
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLineResponse>>(calculated.Error);
        }

        return calculated.Value
            .Select(x => new TypicalBasketLineResponse(x.ProductId, x.Quantity, x.SeenIn, x.OccasionCount))
            .ToArray();
    }

    private sealed record HistoryRow(Guid ProductId, int Quantity, DateTime CreatedAtUtc);
}
