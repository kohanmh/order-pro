namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

internal sealed class GetVisitOrderSummariesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitOrderSummariesQuery, IReadOnlyList<VisitOrderSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<VisitOrderSummaryResponse>>> Handle(
        GetVisitOrderSummariesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VisitId == Guid.Empty)
        {
            return Array.Empty<VisitOrderSummaryResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                o.Id,
                o.CreatedAtUtc,
                o.TotalMinorUnits,
                o.Currency
            FROM [ordering].Orders AS o
            WHERE o.VisitId = @VisitId
              AND (@CreatedByUserId IS NULL OR o.CreatedByUserId = @CreatedByUserId)
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;

        List<VisitOrderSummaryResponse> rows = (await connection.QueryAsync<VisitOrderSummaryResponse>(
            new CommandDefinition(
                sql,
                new { request.VisitId, request.CreatedByUserId },
                cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
