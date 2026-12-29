using Dapper;
using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed partial class ProductCardQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IProductCardQueryRepository
{
    private const string CardColumns =
        """
        p.[Id],
        p.[Name],
        p.[Slug],
        p.[Sku],
        p.[Barcode],
        p.[BrandId],
        p.[TaxRateId],
        p.[Description],
        p.[Unit],
        p.[MinOrderQuantity],
        p.[MaxOrderQuantity],
        p.[PackSize],
        p.[PiecesPerCarton],
        p.[BasePrice],
        p.[IsActive],
        p.[IsFeatured],
        p.[SortOrder],
        p.[UpdatedAtUtc],
        p.[VendorID]
        """;

    private const string ByIdsCardColumns =
        """
        p.[Id],
        p.[Name],
        p.[Slug],
        p.[Sku],
        p.[Barcode],
        p.[BrandId],
        p.[TaxRateId],
        p.[Description],
        p.[Unit],
        p.[MinOrderQuantity],
        p.[MaxOrderQuantity],
        p.[PackSize],
        p.[PiecesPerCarton],
        p.[BasePrice],
        CONVERT(bit, 1) AS [IsActive],
        p.[IsFeatured],
        0 AS [SortOrder],
        CONVERT(datetime2, '00010101', 112) AS [UpdatedAtUtc],
        p.[VendorID]
        """;

    public async Task<IReadOnlyList<ProductCardRow>> LoadActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        bool compactForByIds = false,
        bool requireActiveCategory = true,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        const string whereSql = "WHERE p.IsActive = 1 AND p.Id IN @Ids AND (@RequireActiveCategory = 0 OR "
            + StorefrontScopeSql.HasActiveCategorySql + ")";
        const string fullSql =
            $"""
            SELECT
                {CardColumns}
            FROM [catalog].Products AS p
            {whereSql}
            """;
        const string compactSql =
            $"""
            SELECT
                {ByIdsCardColumns}
            FROM [catalog].Products AS p
            {whereSql}
            """;

        return (await executor.QueryAsync<ProductCardRow>(
            QueryConsistency.Eventual, "catalog.Card.ProductCardRow", compactForByIds ? compactSql : fullSql,
            new { Ids = ids, RequireActiveCategory = requireActiveCategory }, cancellationToken)).ToList();
    }

    public async Task<ProductCardReadData> LoadCardDataAsync(Guid userId, Guid[] ids, Guid[] brandIds,
        bool compactForByIds, CancellationToken cancellationToken)
    {
        Dictionary<Guid, BrandCardRow> brands = [];
        if (brandIds.Length > 0)
        {
            const string fullBrandSql =
                """
                SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            const string compactBrandSql =
                """
                SELECT [Id], [Name], [Slug], '' AS [LatinName], [ImagePath], 0 AS [Priority],
                       CONVERT(bit, 0) AS [IsActive], CONVERT(bit, 0) AS [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            IEnumerable<BrandCardRow> brandRows = await executor.QueryAsync<BrandCardRow>(
            QueryConsistency.Eventual, "catalog.Card.BrandCardRow", compactForByIds ? compactBrandSql : fullBrandSql,
                new { Ids = brandIds }, cancellationToken);
            brands = brandRows.ToDictionary(x => x.Id);
        }

        const string linkSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        var links = (await executor.QueryAsync<ProductCategoryRow>(
            QueryConsistency.Eventual, "catalog.Card.ProductCategoryRow", linkSql, new { Ids = ids }, cancellationToken)).ToList();

        const string fullCategorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        const string compactCategorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, 0 AS SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        var allCategories = (await executor.QueryAsync<CategoryCardRow>(
            QueryConsistency.Eventual, "catalog.Card.CategoryCardRow", compactForByIds ? compactCategorySql : fullCategorySql, null, cancellationToken)).ToList();
        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        var taxMap = (await executor.QueryAsync<TaxRateCandidate>(
            QueryConsistency.Eventual, "catalog.Card.TaxRateCandidate", taxSql, null, cancellationToken)).ToDictionary(x => x.Id);

        const string fullImageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC
            """;
        const string compactImageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], '' AS [AltText], [IsPrimary], 0 AS [SortOrder]
            FROM [catalog].ProductImages AS image
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY image.[SortOrder] ASC
            """;
        var images = (await executor.QueryAsync<ImageCardRow>(
            QueryConsistency.Eventual, "catalog.Card.ImageCardRow", compactForByIds ? compactImageSql : fullImageSql,
            new { Ids = ids }, cancellationToken)).ToList();

        HashSet<Guid> wished = [];
        if (userId != Guid.Empty)
        {
            const string wishSql =
                """
                SELECT ProductId
                FROM [catalog].WishlistItems
                WHERE UserId = @UserId AND ProductId IN @Ids
                """;
            IEnumerable<Guid> wishRows = await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual, "catalog.Card.Guid", wishSql, new { UserId = userId, Ids = ids }, cancellationToken);
            wished = wishRows.ToHashSet();
        }

        return new ProductCardReadData(brands, links, allCategories, taxMap, images, wished);
    }

    public Task<IReadOnlyList<AudienceProductRow>> LoadAudienceAsync(IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT ProductId, Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId IN @ProductIds
            """;
        return executor.QueryAsync<AudienceProductRow>(QueryConsistency.Eventual, "catalog.Card.Audience", sql,
            new { ProductIds = productIds }, cancellationToken);
    }

    public Task<IReadOnlyList<ProductCardRow>> FindByBarcodeAsync(string key, string sku, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT
                {CardColumns}
            FROM [catalog].Products AS p
            WHERE (p.Barcode = @Key OR p.Sku = @Sku)
                AND {StorefrontScopeSql.HasActiveCategorySql};
            """;

        return executor.QueryAsync<ProductCardRow>(QueryConsistency.Eventual, "catalog.Card.Barcode", sql,
            new { Key = key, Sku = sku }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> LoadAssignedCategoryIdsAsync(Guid productId, CancellationToken cancellationToken)
    {
        const string sql = "SELECT CategoryId FROM [catalog].ProductCategories WHERE ProductId = @ProductId;";
        return executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Card.AssignedCategories", sql,
            new { ProductId = productId }, cancellationToken);
    }

    public Task<IReadOnlyList<ProductCardRow>> LoadSubstituteCandidatesAsync(
        Guid productId, Guid? brandId, IReadOnlyList<Guid> categoryIds, Guid[] storeProductIds,
        CatalogStorefrontContext? scope, int offset, int limit, CancellationToken cancellationToken)
    {
        bool hasCategories = categoryIds.Count > 0;
        string sql =
            $"""
            SELECT
                {CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND {StorefrontScopeSql.HasActiveCategorySql}
                AND p.Id <> @Id
                AND p.Id IN (
                    SELECT CAST([value] AS uniqueidentifier)
                    FROM OPENJSON(@StoreProductIds)
                )
                AND (
                    (@BrandId IS NOT NULL AND p.BrandId = @BrandId)
                    OR (
                        @HasCategories = 1
                        AND EXISTS (
                            SELECT 1
                            FROM [catalog].ProductCategories AS pc
                            WHERE pc.ProductId = p.Id AND pc.CategoryId IN @CategoryIds
                        )
                    )
                )
                AND (
                    @ApplyAudience = 0
                    OR (
                        (
                            NOT EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id AND par.Kind = N'CustomerCategory'
                            )
                            OR EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id
                                    AND par.Kind = N'CustomerCategory'
                                    AND par.AudienceId IN @CustomerCategoryIds
                            )
                        )
                        AND (
                            NOT EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id AND par.Kind = N'StoreCategory'
                            )
                            OR EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id
                                    AND par.Kind = N'StoreCategory'
                                    AND par.AudienceId IN @StoreCategoryIds
                            )
                        )
                    )
                )
            ORDER BY CASE WHEN p.BrandId = @BrandId THEN 0 ELSE 1 END, p.Name ASC, p.Id ASC
            OFFSET @Offset ROWS FETCH NEXT @CandidateLimit ROWS ONLY;
            """;

        DynamicParameters parameters = new(new
        {
            Id = productId,
            BrandId = brandId,
            HasCategories = hasCategories ? 1 : 0,
            CategoryIds = hasCategories ? categoryIds : new[] { Guid.Empty },
            StoreProductIds = JsonSerializer.Serialize(storeProductIds)
        });
        parameters.AddDynamicParams(StorefrontScopeSql.AudienceParameters(scope));

        parameters.Add("Offset", offset);
        parameters.Add("CandidateLimit", limit);

        return executor.QueryAsync<ProductCardRow>(QueryConsistency.Eventual, "catalog.Card.Substitutes", sql,
            parameters, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryTreeRow>> LoadCategoryTreeAsync(CancellationToken cancellationToken)
    {
        const string sql = "SELECT Id, ParentId, Slug, IsActive FROM [catalog].Categories";
        return executor.QueryAsync<CategoryTreeRow>(QueryConsistency.Eventual, "catalog.Card.CategoryTree", sql,
            null, cancellationToken);
    }
}
