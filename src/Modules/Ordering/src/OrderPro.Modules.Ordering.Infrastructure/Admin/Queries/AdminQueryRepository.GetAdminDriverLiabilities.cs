using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<GetAdminDriverLiabilitiesQueryHandler.Row>> GetAdminDriverLiabilitiesAsync(string? search, bool hasStatusMatch, bool hasReasonMatch, string[] matchedStatuses, string[] matchedReasons, CancellationToken cancellationToken)
    {
        const string sql = """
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
        return executor.QueryAsync<GetAdminDriverLiabilitiesQueryHandler.Row>(QueryConsistency.Eventual, "ordering.admin.getadmindriverliabilities", sql, new { Search = search, HasStatusMatch = hasStatusMatch ? 1 : 0, HasReasonMatch = hasReasonMatch ? 1 : 0, Statuses = hasStatusMatch ? matchedStatuses : [string.Empty], Reasons = hasReasonMatch ? matchedReasons : [string.Empty] }, cancellationToken);
    }
}
