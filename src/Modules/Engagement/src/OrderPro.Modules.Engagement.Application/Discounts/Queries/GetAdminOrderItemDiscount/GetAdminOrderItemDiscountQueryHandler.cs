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
            SELECT d.Id, d.OrderItemId, d.OrderId, d.PromotionId, d.DiscountId, d.DiscountUsageId,
                   d.Amount, d.CreatedAtUtc
            FROM [engagement].OrderItemDiscounts AS d
            WHERE d.Id = @Id;
            """;
        OrderItemDiscountAdminResponse? row =
            await connection.QuerySingleOrDefaultAsync<OrderItemDiscountAdminResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<OrderItemDiscountAdminResponse>(DiscountErrors.NotFound(request.Id))
            : row;
    }
}
