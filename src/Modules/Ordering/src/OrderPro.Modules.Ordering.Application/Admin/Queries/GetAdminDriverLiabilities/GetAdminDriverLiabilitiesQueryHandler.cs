using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

internal sealed class GetAdminDriverLiabilitiesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDriverLiabilitiesQuery, IReadOnlyList<DriverLiabilityResponse>>
{
    public async Task<Result<IReadOnlyList<DriverLiabilityResponse>>> Handle(
        GetAdminDriverLiabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.DriverLiabilityStatusesMatching(search);
        string[] matchedReasons = search is null ? [] : OrderingStatusDisplay.DriverLiabilityReasonsMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;
        bool hasReasonMatch = matchedReasons.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (250)
                l.Id,
                l.DriverId,
                l.RouteId,
                l.OrderLineId,
                l.ProductId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.AmountMinorUnits,
                l.Reason,
                l.Status,
                l.Note,
                l.RowVersion
            FROM [ordering].DriverLiabilities AS l
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.DriverId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.RouteId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.OrderLineId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.ProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), l.Reason) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), l.Status) LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.Note, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND l.Status IN @Statuses)
                    OR (@HasReasonMatch = 1 AND l.Reason IN @Reasons)
                  )
            ORDER BY l.CreatedAtUtc DESC, l.Id DESC;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    HasStatusMatch = hasStatusMatch ? 1 : 0,
                    HasReasonMatch = hasReasonMatch ? 1 : 0,
                    Statuses = hasStatusMatch ? matchedStatuses : [string.Empty],
                    Reasons = hasReasonMatch ? matchedReasons : [string.Empty]
                },
                cancellationToken: cancellationToken))).AsList();
        return rows.Select(row => new DriverLiabilityResponse(
            row.Id,
            row.DriverId,
            row.RouteId,
            row.OrderLineId,
            row.ProductId,
            row.Quantity,
            row.UnitPriceMinorUnits,
            row.AmountMinorUnits,
            OrderingStatusDisplay.DriverLiabilityReason(row.Reason),
            OrderingStatusDisplay.DriverLiability(row.Status),
            row.Note,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
    }

    private sealed record Row(
        Guid Id,
        Guid DriverId,
        Guid RouteId,
        Guid OrderLineId,
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        long AmountMinorUnits,
        string Reason,
        string Status,
        string Note,
        byte[] RowVersion);
}
