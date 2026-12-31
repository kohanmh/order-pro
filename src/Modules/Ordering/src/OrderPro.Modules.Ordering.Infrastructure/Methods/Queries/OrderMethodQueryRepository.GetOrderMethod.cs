using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods.Queries;

internal sealed partial class OrderMethodQueryRepository
{
    public Task<GetOrderMethodQueryHandler.PaymentRow?> PaymentDetailAsync(Guid id, CancellationToken cancellationToken)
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
                    m.[CreatedAtUtc],
                    m.[UpdatedAtUtc],
                    m.[RowVersion]
                FROM [ordering].PaymentMethods AS m
                WHERE m.[Id] = @Id;
                """;
        return executor.QuerySingleOrDefaultAsync<GetOrderMethodQueryHandler.PaymentRow>(QueryConsistency.Strong, "ordering.payment-method.detail", sql, new { Id = id }, cancellationToken);
    }

    public Task<GetOrderMethodQueryHandler.DeliveryRow?> DeliveryDetailAsync(Guid id, CancellationToken cancellationToken)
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
                m.[CreatedAtUtc],
                m.[UpdatedAtUtc],
                m.[RowVersion]
            FROM [ordering].DeliveryMethods AS m
            WHERE m.Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<GetOrderMethodQueryHandler.DeliveryRow>(QueryConsistency.Strong, "ordering.delivery-method.detail", sql, new { Id = id }, cancellationToken);
    }
}
