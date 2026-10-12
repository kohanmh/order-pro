using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscount;

internal sealed class GetAdminOrderItemDiscountQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemDiscountQuery, OrderItemDiscountAdminResponse>
{
    public async Task<Result<OrderItemDiscountAdminResponse>> Handle(
        GetAdminOrderItemDiscountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT oid.Id, oid.OrderItemId, oid.OrderId, oid.PromotionId, oid.DiscountId, oid.DiscountUsageId,
                   oid.Amount, oid.CreatedAtUtc, d.Code AS DiscountCode, d.Name AS DiscountName
            FROM [engagement].OrderItemDiscounts AS oid
            LEFT JOIN [engagement].Discounts AS d ON d.Id = oid.DiscountId
            WHERE oid.Id = @Id;
            """;
        OrderItemDiscountAdminResponse? row =
            await connection.QuerySingleOrDefaultAsync<OrderItemDiscountAdminResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<OrderItemDiscountAdminResponse>(DiscountErrors.NotFound(request.Id))
            : row;
    }
}
