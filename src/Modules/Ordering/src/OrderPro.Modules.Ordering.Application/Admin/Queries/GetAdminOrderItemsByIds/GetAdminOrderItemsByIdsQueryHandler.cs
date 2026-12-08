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
            $"""
            SELECT
                l.[Id]                   AS {nameof(AdminOrderItemResponse.Id)},
                l.[OrderId]              AS {nameof(AdminOrderItemResponse.OrderId)},
                l.[ProductId]            AS {nameof(AdminOrderItemResponse.ProductId)},
                l.[VendorProductId]      AS {nameof(AdminOrderItemResponse.VendorProductId)},
                l.[VendorBranchId]       AS {nameof(AdminOrderItemResponse.VendorBranchId)},
                l.[Quantity]             AS {nameof(AdminOrderItemResponse.Quantity)},
                l.[UnitPriceMinorUnits]  AS {nameof(AdminOrderItemResponse.UnitPriceMinorUnits)},
                l.[DiscountMinorUnits]   AS {nameof(AdminOrderItemResponse.DiscountMinorUnits)},
                l.[TaxMinorUnits]        AS {nameof(AdminOrderItemResponse.TaxMinorUnits)},
                l.[Currency]             AS {nameof(AdminOrderItemResponse.Currency)},
                l.[ProductNameSnapshot]  AS {nameof(AdminOrderItemResponse.ProductNameSnapshot)},
                l.[ProductSkuSnapshot]   AS {nameof(AdminOrderItemResponse.ProductSkuSnapshot)}
            FROM [ordering].[OrderLines] AS l
            INNER JOIN [ordering].[Orders] AS o ON o.[Id] = l.[OrderId]
            WHERE l.[Id] IN @Ids;
            """;

        List<AdminOrderItemResponse> rows = (await connection.QueryAsync<AdminOrderItemResponse>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
