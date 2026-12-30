using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductIdSearchRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IProductIdSearchRepository
{
    public Task<IReadOnlyList<Guid>> SearchAsync(string term, string rawTerm, string normalized, string rawNormalized,
        bool includeInactive, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) p.[Id]
            FROM [catalog].Products AS p
            WHERE
                (@IncludeInactive = 1 OR p.[IsActive] = 1)
                AND (
                    p.Name LIKE '%' + @Search + '%'
                    OR p.Slug LIKE '%' + @Search + '%'
                    OR p.Sku = @Search
                    OR p.Sku = @RawSearch
                    OR LOWER(p.Sku) LIKE N'%' + LOWER(@Search) + N'%'
                    OR p.Barcode = @Search
                    OR p.Barcode = @RawSearch
                    OR p.SearchName LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
                    OR (@RawNormalized <> '' AND p.SearchName LIKE '%' + @RawNormalized + '%')
                )
            ORDER BY p.Name ASC;
            """;

        return executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.SearchProductIds", sql, new
        {
            Search = term,
            RawSearch = rawTerm,
            Normalized = normalized,
            RawNormalized = rawNormalized,
            IncludeInactive = includeInactive ? 1 : 0
        }, cancellationToken);
    }
}
