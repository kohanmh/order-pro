using OrderPro.Modules.Ordering.Domain.Checkout;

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

        DateTime? sinceUtc = null;
        if (request.PeriodDays is int days && days > 0)
        {
            int clamped = Math.Clamp(days, 1, 3660);
            sinceUtc = DateTime.UtcNow.AddDays(-clamped);
        }

        const string sql =
            """
            SELECT TOP (10000)
                l.[ProductId],
                l.[Quantity],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            INNER JOIN [ordering].OrderLines AS l ON l.OrderId = o.Id
            WHERE o.UserId = @ActorUserId
              AND (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
              AND (@SinceUtc IS NULL OR o.CreatedAtUtc >= @SinceUtc)
              AND o.Status NOT IN (0, 8, 9); -- exclude Draft, Cancelled, Rejected
            """;

        List<HistoryRow> history = (await connection.QueryAsync<HistoryRow>(
            new CommandDefinition(
                sql,
                new
                {
                    request.ActorUserId,
                    request.CustomerId,
                    request.StoreId,
                    SinceUtc = sinceUtc
                },
                cancellationToken: cancellationToken))).AsList();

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
