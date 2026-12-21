using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;

internal sealed class SearchAdminVendorProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalogApi)
    : IQueryHandler<SearchAdminVendorProductsQuery, SearchAdminVendorProductsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchAdminVendorProductsResponse>> Handle(
        SearchAdminVendorProductsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VendorProductSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchAdminVendorProductsResponse>(VendorProductErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        Guid? vendorBranchId = request.VendorBranchId is Guid id && id != Guid.Empty ? id : null;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalogApi.SearchProductIdsAsync(search, cancellationToken))
                    .Where(productId => productId != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasSearch = search is not null;
        bool hasProductMatch = matchedProductIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.[Id],
                p.[ProductId],
                p.[VendorSku],
                p.[CreatedAtUtc]
            FROM [pricing].VendorProducts AS p
            WHERE p.[IsActive] = 1
              AND (@VendorBranchId IS NULL OR p.[VendorBranchId] = @VendorBranchId)
              AND (
                    @HasSearch = 0
                    OR LOWER(p.[VendorSku]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), p.[ProductId]) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND p.[ProductId] IN @ProductIds)
                  )
              AND (
                    @CreatedAt IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAt
                    OR (
                        p.[CreatedAtUtc] = @CreatedAt
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<VendorProductRow> items = (await connection.QueryAsync<VendorProductRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search ?? string.Empty,
                    HasSearch = hasSearch ? 1 : 0,
                    HasProductMatch = hasProductMatch ? 1 : 0,
                    ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
                    VendorBranchId = vendorBranchId,
                    CreatedAt = request.All ? null : cursor?.CreatedAt,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchAdminVendorProductsResponse(
                await MapAsync(items, cancellationToken),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VendorProductRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VendorProductSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchAdminVendorProductsResponse(
            await MapAsync(items, cancellationToken),
            nextCursor,
            hasNextPage);
    }

    private async Task<IReadOnlyList<SearchAdminVendorProductResponse>> MapAsync(
        List<VendorProductRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] productIds = [.. rows.Select(r => r.ProductId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyList<CatalogProductLookupItem> products =
            await catalogApi.LookupProductsAsync(productIds, cancellationToken);
        var names = products
            .Where(p => p.Id != Guid.Empty && !string.IsNullOrWhiteSpace(p.Name))
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First().Name);

        return rows
            .Select(row => new SearchAdminVendorProductResponse(
                row.Id,
                row.ProductId,
                names.GetValueOrDefault(row.ProductId) ?? string.Empty,
                string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku))
            .ToList();
    }

    private sealed record VendorProductRow(
        Guid Id,
        Guid ProductId,
        string VendorSku,
        DateTime CreatedAtUtc);
}
