using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts.ProductDiscountFactsReader;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductDiscountQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IProductDiscountQueryRepository
{
    public Task<IReadOnlyList<ProductFactsRow>> LoadDiscountProductsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string productSql =
            """
            SELECT
                p.[Id],
                p.[Name],
                p.[Sku],
                p.[Unit],
                p.[MinOrderQuantity],
                p.[MaxOrderQuantity],
                p.[PackSize],
                p.[PiecesPerCarton],
                p.[TaxRateId],
                p.[VendorID]
            FROM [catalog].Products AS p
            WHERE p.Id IN @Ids AND p.IsActive = 1;
            """;

        return executor.QueryAsync<ProductFactsRow>(QueryConsistency.Strong, "catalog.Discount.LoadDiscountProductsAsync", productSql,
            new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryLinkRow>> LoadProductCategoriesAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string categoryLinkSql =
            """
            SELECT [ProductId], [CategoryId]
            FROM [catalog].ProductCategories
            WHERE [ProductId] IN @Ids
            ORDER BY [ProductId], [CategoryId];
            """;

        return executor.QueryAsync<CategoryLinkRow>(QueryConsistency.Strong, "catalog.Discount.LoadProductCategoriesAsync", categoryLinkSql,
            new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<TaxCategoryNode>> LoadTaxCategoriesAsync(CancellationToken cancellationToken)
    {
        const string categorySql =
            """
            SELECT [Id], [Name], [ParentId], [TaxRateId], [IsActive]
            FROM [catalog].Categories
            """;

        return executor.QueryAsync<TaxCategoryNode>(QueryConsistency.Strong, "catalog.Discount.LoadTaxCategoriesAsync", categorySql,
            null, cancellationToken);
    }

    public Task<IReadOnlyList<TaxRateCandidate>> LoadActiveTaxRatesAsync(CancellationToken cancellationToken)
    {
        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;

        return executor.QueryAsync<TaxRateCandidate>(QueryConsistency.Strong, "catalog.Discount.LoadActiveTaxRatesAsync", taxSql,
            null, cancellationToken);
    }

    public Task<IReadOnlyList<MethodRow>> LoadMethodRestrictionsAsync(Guid[] allCategoryIds, CancellationToken cancellationToken)
    {
        const string restrictionSql =
            """
            SELECT [CategoryId], [Kind], [MethodId]
            FROM [catalog].CategoryMethodRestrictions
            WHERE [CategoryId] IN @Ids
            """;

        return executor.QueryAsync<MethodRow>(QueryConsistency.Strong, "catalog.Discount.LoadMethodRestrictionsAsync", restrictionSql,
            new { Ids = allCategoryIds }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> LoadPermittedCandidatesAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string productSql =
            """
            SELECT p.[Id]
            FROM [catalog].Products AS p
            WHERE p.Id IN @Ids AND p.IsActive = 1
            """ + " AND " + StorefrontScopeSql.HasActiveCategorySql + ";";

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "catalog.Discount.LoadPermittedCandidatesAsync", productSql,
            new { Ids = ids }, cancellationToken);
    }
}
