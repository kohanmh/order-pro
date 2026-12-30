using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

internal sealed class GetAdminCartItemsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetAdminCartItemsQuery, PaginatedResult<AdminCartItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminCartItemResponse>>> Handle(
        GetAdminCartItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        Guid? cartId = request.CartId is Guid id && id != Guid.Empty ? id : null;
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, includeInactive: true, cancellationToken))
                    .Where(item => item != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filterParameters,
            cancellationToken: cancellationToken));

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
        List<AdminCartItemResponse> items = (await connection.QueryAsync<AdminCartItemResponse>(
            new CommandDefinition(dataSql,
            parameters, cancellationToken: cancellationToken))).AsList();
        return new PaginatedResult<AdminCartItemResponse>(items, page, pageSize, totalCount);
    }
}
