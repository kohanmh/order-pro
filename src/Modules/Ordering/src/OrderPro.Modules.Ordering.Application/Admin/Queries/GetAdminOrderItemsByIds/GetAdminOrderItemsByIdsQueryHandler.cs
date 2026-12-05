using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;

internal sealed class GetAdminOrderItemsByIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemsByIdsQuery, IReadOnlyList<AdminOrderItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(
        GetAdminOrderItemsByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. request.Ids.Where(id => id != Guid.Empty).Distinct().Take(250)];
        if (ids.Length == 0)
        {
            return Array.Empty<AdminOrderItemResponse>();
        }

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
            WHERE l.Id IN @Ids;
            """;

        List<AdminOrderItemResponse> rows = (await connection.QueryAsync<AdminOrderItemResponse>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
