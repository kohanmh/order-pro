using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods.Queries;

internal sealed partial class OrderMethodQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IOrderMethodQueryRepository
{
    public Task<IReadOnlyList<OrderMethodLookupResponse>> LookupAsync(string kind, string? search, CancellationToken cancellationToken)
    {
        if (kind == "payment")
        {
            const string sql = """
                SELECT
                    m.[Id],
                    m.[Name]
                FROM [ordering].PaymentMethods AS m
                WHERE m.[IsActive]=1
                  AND (
                        @Search IS NULL
                        OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                        OR LOWER(m.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                      )
                ORDER BY m.[IsDefault] DESC, m.[SortOrder];
                """;
            return executor.QueryAsync<OrderMethodLookupResponse>(QueryConsistency.Strong, "ordering.payment-method.lookup", sql, new { Search = search }, cancellationToken);
        }

        const string deliverySql = """
            SELECT
                m.[Id],
                m.[Name]
            FROM [ordering].DeliveryMethods AS m
            WHERE m.[IsActive]=1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY m.[IsDefault] DESC, m.[SortOrder];
            """;
        return executor.QueryAsync<OrderMethodLookupResponse>(QueryConsistency.Strong, "ordering.delivery-method.lookup", deliverySql, new { Search = search }, cancellationToken);
    }
}
