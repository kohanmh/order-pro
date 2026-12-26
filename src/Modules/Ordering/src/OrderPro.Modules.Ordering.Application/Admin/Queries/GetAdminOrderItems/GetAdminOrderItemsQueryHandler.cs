using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;

internal sealed class GetAdminOrderItemsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemsQuery, IReadOnlyList<AdminOrderItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(
        GetAdminOrderItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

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
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.ProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.VendorProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.VendorBranchId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductNameSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductSkuSnapshot, N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY l.Id;
            """;

        List<AdminOrderItemResponse> rows = (await connection.QueryAsync<AdminOrderItemResponse>(
            new CommandDefinition(sql,
            new { request.OrderId, Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
