using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<AdminCartItemResponse> rows)> GetAdminCartItemsAsync(Guid? cartId, string? search, bool hasProductMatch, Guid[] matchedProductIds, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [ordering].CartItems AS i
            WHERE (@CartId IS NULL OR i.CartId = @CartId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), i.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), i.CartId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), i.ProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), i.VendorProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), i.VendorId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), i.VendorBranchId) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND i.ProductId IN @ProductIds)
                  )
            """;
        var filterParameters = new
        {
            CartId = cartId,
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadmincartitems.count",
            $"SELECT COUNT(*) {baseSql};",
            filterParameters, cancellationToken);

        string dataSql =
            $"""
            SELECT
                i.Id,
                i.CartId,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.Quantity,
                i.UnitPriceMinorUnits,
                i.UnitPriceMinorUnits * i.Quantity AS TotalMinorUnits,
                i.Currency,
                i.PricedAtUtc
            {baseSql}
            ORDER BY i.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var parameters = new
        {
            filterParameters.CartId,
            filterParameters.Search,
            filterParameters.HasProductMatch,
            filterParameters.ProductIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        IReadOnlyList<AdminCartItemResponse> items = await executor.QueryAsync<AdminCartItemResponse>(QueryConsistency.Strong, "ordering.admin.getadmincartitems.page", dataSql,
            parameters, cancellationToken);
        return (totalCount, items);
    }

}
