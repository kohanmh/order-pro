using OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductLookupQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IProductLookupQueryRepository
{
    public async Task<List<ProductLookupItemResponse>> GetProductLookupsAsync(Guid[] ids, CancellationToken cancellationToken)
    {

        const string sql =
            """
            SELECT
                p.[Id] AS Id,
                p.[Name] AS Name,
                p.[Sku] AS Sku,
                p.[MinOrderQuantity] AS MinOrderQuantity,
                p.[MaxOrderQuantity] AS MaxOrderQuantity,
                p.[PackSize] AS PackSize,
                p.[PiecesPerCarton] AS PiecesPerCarton,
                p.[BasePrice] AS BasePrice,
                p.[VendorID] AS VendorId,
                p.[IsActive] AS IsActive,
                ISNULL(t.[Percent], 0) AS TaxPercent
            FROM [catalog].[Products] AS p
            LEFT JOIN [catalog].[TaxRates] AS t
                ON t.[Id] = p.[TaxRateId] AND t.[IsActive] = 1
            WHERE p.[Id] IN @Ids;
            """;

        var rows = (await executor.QueryAsync<ProductLookupItemResponse>(
            QueryConsistency.Eventual, "catalog.GetProductLookups",
            sql, new { Ids = ids }, cancellationToken)).ToList();

        return rows;
    }

    public async Task<Guid[]> GetProductsWithoutCategoryAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT p.Id
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND NOT EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                )
            ORDER BY p.Id;
            """;

        Guid[] ids = (await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual, "catalog.GetProductsWithoutCategory",
            sql, null, cancellationToken)).ToArray();

        return ids;
    }

    public Task<IReadOnlyList<ProductSearchRow>> SearchAsync(ProductSearchFilter filter, CancellationToken cancellationToken) =>
        executor.QueryAsync<ProductSearchRow>(
            QueryConsistency.Eventual, "catalog.SearchProducts", ProductLookupSql.SearchSql, filter, cancellationToken);

    public Task<IReadOnlyList<ProductLookupRow>> LookupAsync(Guid[] ids, CancellationToken cancellationToken) =>
        executor.QueryAsync<ProductLookupRow>(
            QueryConsistency.Eventual, "catalog.LookupProducts", ProductLookupSql.LookupSql, new { Ids = ids }, cancellationToken);

    public Task<IReadOnlyList<OwnedProductResponse>> GetActiveOwnedProductsAsync(Guid[] vendorIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.[Id],
                p.[VendorID] AS VendorId,
                p.[MinOrderQuantity],
                p.[MaxOrderQuantity],
                p.[PackSize],
                p.[IsActive]
            FROM [catalog].[Products] AS p
            INNER JOIN OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$') AS owner
                ON owner.Id = p.[VendorID]
            WHERE p.[IsActive] = 1
              AND p.[VendorID] IS NOT NULL
              AND p.[VendorID] <> @EmptyId;
            """;
        return executor.QueryAsync<OwnedProductResponse>(QueryConsistency.Strong, "catalog.ActiveOwnedProducts", sql,
            new { VendorIds = System.Text.Json.JsonSerializer.Serialize(vendorIds), EmptyId = Guid.Empty }, cancellationToken);
    }
}
