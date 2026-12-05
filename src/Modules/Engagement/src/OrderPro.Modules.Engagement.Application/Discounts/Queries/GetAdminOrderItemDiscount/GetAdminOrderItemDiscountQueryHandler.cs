using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscount;

internal sealed class GetAdminOrderItemDiscountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderingClient ordering)
    : IQueryHandler<GetAdminOrderItemDiscountQuery, OrderItemGetAdminDiscountsResponse>
{
    public async Task<Result<OrderItemGetAdminDiscountsResponse>> Handle(
        GetAdminOrderItemDiscountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                oid.Id,
                oid.OrderItemId,
                oid.OrderId,
                oid.DiscountUsageId,
                oid.Amount,
                oid.CreatedAtUtc,
                oid.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode
            FROM [engagement].OrderItemDiscounts AS oid
            LEFT JOIN [engagement].Discounts AS d ON d.Id = oid.DiscountId
            WHERE oid.Id = @Id;
            """;

        OrderItemDiscountRow? row = await connection.QuerySingleOrDefaultAsync<OrderItemDiscountRow>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<OrderItemGetAdminDiscountsResponse>(DiscountErrors.NotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, OrderItemSnapshot> orderItems = await ordering.GetOrderItemsAsync(
            [row.OrderItemId],
            request.AccessToken,
            cancellationToken);

        return OrderItemDiscountAdminMapping.Map(row, orderItems);
    }
}

