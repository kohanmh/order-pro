using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;
using OrderRow = OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders.GetIntelligenceOrdersQueryHandler.OrderRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository
{
    public Task<IReadOnlyList<GetIntelligenceOrdersQueryHandler.OrderRow>> GetIntelligenceOrdersHeadersAsync(Guid? customerId, string? search, bool hasStatusMatch, int[] statusMatches, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (500)
                o.[Id],
                o.[UserId],
                o.[CustomerId],
                o.[Status],
                o.[SubtotalMinorUnits],
                o.[DiscountMinorUnits],
                o.[TaxMinorUnits],
                o.[TotalMinorUnits],
                o.[Currency],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            WHERE (@CustomerId IS NULL OR o.[CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[UserId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[CustomerId]) LIKE N'%' + @Search + N'%'
                    OR LOWER(o.[Currency]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasStatusMatch = 1 AND o.[Status] IN @StatusMatches)
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].OrderLines AS l
                        WHERE l.[OrderId] = o.[Id]
                          AND (
                                CONVERT(nvarchar(36), l.[Id]) LIKE N'%' + @Search + N'%'
                                OR CONVERT(nvarchar(36), l.[ProductId]) LIKE N'%' + @Search + N'%'
                              )
                    )
                  )
            ORDER BY o.[CreatedAtUtc] DESC;
            """;
        return executor.QueryAsync<GetIntelligenceOrdersQueryHandler.OrderRow>(QueryConsistency.Strong, "ordering.intelligence.getintelligenceordersheadersasync", sql, new { CustomerId = customerId, Search = search, HasStatusMatch = hasStatusMatch ? 1 : 0, StatusMatches = hasStatusMatch ? statusMatches : [int.MinValue] }, cancellationToken);
    }
}
