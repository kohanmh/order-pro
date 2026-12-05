using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItem;

internal sealed class GetAdminOrderItemQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemQuery, AdminOrderItemResponse>
{
    public async Task<Result<AdminOrderItemResponse>> Handle(
        GetAdminOrderItemQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                l.Id,
                l.OrderId,
                l.ProductId,
                l.VendorProductId,
                l.VendorBranchId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.DiscountMinorUnits,
                l.TaxMinorUnits,
                l.Currency,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot
            FROM [ordering].OrderLines AS l
            INNER JOIN [ordering].Orders AS o ON o.Id = l.OrderId
            WHERE l.Id = @OrderItemId;
            """;

        AdminOrderItemResponse? row = await connection.QuerySingleOrDefaultAsync<AdminOrderItemResponse>(
            new CommandDefinition(sql, new { request.OrderItemId }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<AdminOrderItemResponse>(OrderErrors.ItemNotFound(request.OrderItemId))
            : row;
    }
}
