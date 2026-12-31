using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods.Queries;

internal sealed partial class OrderMethodQueryRepository
{
    public Task<IReadOnlyList<GetOrderMethodsQueryHandler.PaymentRow>> PaymentListAsync(bool activeOnly, string? search, CancellationToken cancellationToken)
    {
        const string sql = """
                SELECT
                    m.[Id],
                    m.[Code],
                    m.[Name],
                    m.[Description],
                    m.[SortOrder],
                    m.[IsDefault],
                    m.[IsActive],
                    m.[UsesCustomerCredit],
                    m.[UsesWallet],
                    m.[RowVersion]
                FROM [ordering].PaymentMethods AS m
                WHERE (@ActiveOnly = 0 OR m.[IsActive] = 1)
                  AND (
                        @Search IS NULL
                        OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                        OR m.[Code] LIKE N'%' + @Search + N'%'
                        OR m.[Name] LIKE N'%' + @Search + N'%'
                        OR ISNULL(m.[Description], N'') LIKE N'%' + @Search + N'%'
                      )
                ORDER BY m.[IsDefault] DESC, m.[Id];
                """;
        return executor.QueryAsync<GetOrderMethodsQueryHandler.PaymentRow>(QueryConsistency.Strong, "ordering.payment-method.list", sql, new { ActiveOnly = activeOnly, Search = search }, cancellationToken);
    }

    public Task<IReadOnlyList<GetOrderMethodsQueryHandler.DeliveryRow>> DeliveryListAsync(bool activeOnly, string? search, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                m.Id,
                m.Code,
                m.Name,
                m.Description,
                m.SortOrder,
                m.IsDefault,
                m.IsActive,
                m.RowVersion
            FROM [ordering].DeliveryMethods AS m
            WHERE (@ActiveOnly = 0 OR m.IsActive = 1)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'
                    OR m.Code LIKE N'%' + @Search + N'%'
                    OR m.Name LIKE N'%' + @Search + N'%'
                    OR ISNULL(m.Description, N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY m.IsDefault DESC, m.SortOrder, m.Id;
            """;
        return executor.QueryAsync<GetOrderMethodsQueryHandler.DeliveryRow>(QueryConsistency.Strong, "ordering.delivery-method.list", sql, new { ActiveOnly = activeOnly, Search = search }, cancellationToken);
    }
}
