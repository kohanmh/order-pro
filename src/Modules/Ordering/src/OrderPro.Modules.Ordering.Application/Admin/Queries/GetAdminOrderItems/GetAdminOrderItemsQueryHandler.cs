using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;

internal sealed class GetAdminOrderItemsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemsQuery, IReadOnlyList<AdminOrderItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(
        GetAdminOrderItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (250)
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
            WHERE (@OrderId IS NULL OR l.OrderId = @OrderId)
            ORDER BY l.Id;
            """;

        List<AdminOrderItemResponse> rows = (await connection.QueryAsync<AdminOrderItemResponse>(
            new CommandDefinition(sql,
            new { request.OrderId }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
