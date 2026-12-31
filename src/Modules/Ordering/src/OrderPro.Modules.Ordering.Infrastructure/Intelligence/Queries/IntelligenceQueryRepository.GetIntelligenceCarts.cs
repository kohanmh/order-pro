using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository
{
    public Task<IReadOnlyList<IntelligenceCartResponse>> GetIntelligenceCartsAsync(Guid? customerId, string? search, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (500)
                c.[Id],
                c.[UserId],
                c.[CustomerId],
                c.[StoreId],
                (SELECT COUNT(*) FROM [ordering].CartItems AS i WHERE i.CartId = c.Id) AS ItemCount,
                (SELECT ISNULL(SUM(CAST(i.UnitPriceMinorUnits AS bigint) * i.Quantity), 0)
                 FROM [ordering].CartItems AS i WHERE i.CartId = c.Id) AS SubtotalMinorUnits,
                ISNULL((SELECT TOP (1) i.Currency FROM [ordering].CartItems AS i WHERE i.CartId = c.Id), '') AS Currency,
                c.UpdatedAtUtc
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.[CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[UserId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[CustomerId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[StoreId]) LIKE N'%' + @Search + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id
                          AND LOWER(i.Currency) LIKE N'%' + LOWER(@Search) + N'%'
                    )
                  )
            ORDER BY c.[UpdatedAtUtc] DESC;
            """;
        return executor.QueryAsync<IntelligenceCartResponse>(QueryConsistency.Eventual, "ordering.intelligence.getintelligencecarts", sql, new { CustomerId = customerId, Search = search }, cancellationToken);
    }
}
