using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.GetProductsQueryHandler;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductListingQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor)
    : IProductListingQueryRepository
{
    private static readonly QueryResultSet<(SectionRow? Section, IReadOnlyList<RestrictionRow> Restrictions)> SectionMapping =
        QueryResultSet.Read<SectionRow>().Then(QueryResultSet.Read<RestrictionRow>())
            .Select(sets => (sets.First.Count == 0 ? null : sets.First[0], sets.Next));

    private static readonly QueryResultSet<ProductCardReadData> CardMapping =
        QueryResultSet.Read<BrandCardRow>()
            .Then(QueryResultSet.Read<ProductCategoryRow>())
            .Then(QueryResultSet.Read<CategoryCardRow>())
            .Then(QueryResultSet.Read<TaxRateCandidate>())
            .Then(QueryResultSet.Read<ImageCardRow>())
            .Then(QueryResultSet.Read<Guid>())
            .Select(sets =>
            {
                (((((IReadOnlyList<BrandCardRow> brands, IReadOnlyList<ProductCategoryRow> links),
                    IReadOnlyList<CategoryCardRow> categories), IReadOnlyList<TaxRateCandidate> taxes),
                    IReadOnlyList<ImageCardRow> images), IReadOnlyList<Guid> wishes) = sets;
                return new ProductCardReadData(
                    brands.ToDictionary(row => row.Id), links, categories,
                    taxes.ToDictionary(row => row.Id), images, wishes.ToHashSet());
            });

    public Task<(SectionRow? Section, IReadOnlyList<RestrictionRow> Restrictions)> LoadSectionAsync(
        Guid sectionId, DateTime now, CancellationToken cancellationToken)
    {
        const string sectionSql =
            """
            SELECT Id, Title, DisplayType, CategoryId, SortOrder, MaxProducts, StartsAtUtc, EndsAtUtc
            FROM [catalog].HomepageSections
            WHERE Id = @SectionId
                AND IsActive = 1
                AND (StartsAtUtc IS NULL OR StartsAtUtc <= @Now)
                AND (EndsAtUtc IS NULL OR EndsAtUtc >= @Now);
            SELECT SectionId, Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId = @SectionId;
            """;

        return executor.QueryBatchAsync(QueryConsistency.Strong, "catalog.Products.Section", sectionSql,
            new { SectionId = sectionId, Now = now }, SectionMapping, cancellationToken);
    }

    public async Task<Guid[]> LoadCuratedSectionIdsAsync(Guid sectionId, CancellationToken cancellationToken)
    {
        const string sectionProductsSql =
            """
            SELECT ProductId
            FROM [catalog].HomepageSectionProducts
            WHERE SectionId = @SectionId
            ORDER BY SortOrder ASC, ProductId ASC;
            """;

        return (await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Products.CuratedSection",
            sectionProductsSql, new { SectionId = sectionId }, cancellationToken)).ToArray();
    }

    public async Task<Guid[]> LoadSectionCategoryProductIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql = "SELECT DISTINCT ProductId FROM [catalog].ProductCategories WHERE CategoryId IN @Ids";
        return (await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Products.SectionCategory",
            sql, new { Ids = ids }, cancellationToken)).ToArray();
    }

    public async Task<Guid[]> LoadCandidateIdsAsync(ProductListingFilter filter, CancellationToken cancellationToken,
        bool optimizeCategory = false)
    {
        const string categoryCandidates =
            " AND p.Id IN (SELECT pc.ProductId FROM [catalog].ProductCategories AS pc INNER JOIN OPENJSON(@CategoryIds) WITH (Id uniqueidentifier '$') AS allowed ON allowed.Id = pc.CategoryId);";
        string sql = optimizeCategory && filter.CategoryIds is not null
            ? "SELECT p.Id " + ProductCatalogSql.BaseSqlWithoutCategory + categoryCandidates
            : "SELECT p.Id " + ProductCatalogSql.BaseSql + ";";
        Task<IReadOnlyList<Guid>> candidates = RequiresCurrentScope(filter)
            ? executor.QueryAsync<Guid>(QueryConsistency.Strong, "catalog.Products.Candidates", sql, Bind(filter), cancellationToken)
            : executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Products.Candidates", sql, Bind(filter), cancellationToken);
        return (await candidates).ToArray();
    }

    public Task<int> CountAsync(ProductListingFilter filter, CancellationToken cancellationToken)
    {
        const string countSql = "SELECT COUNT(*) " + ProductCatalogSql.BaseSql + ";";
        return RequiresCurrentScope(filter)
            ? executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "catalog.Products.Count", countSql, Bind(filter), cancellationToken)
            : executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "catalog.Products.Count", countSql, Bind(filter), cancellationToken);
    }

    public Task<IReadOnlyList<GetProductsRow>> LoadPageAsync(
        ProductListingFilter filter, CancellationToken cancellationToken)
    {
        string dataSql =
            $"""
            SELECT
                {ProductCatalogSql.ProductColumns}
            {ProductCatalogSql.BaseSql}
            ORDER BY
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 1 THEN p.BasePrice END DESC,
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 0 THEN p.BasePrice END ASC,
                p.Name ASC,
                p.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return RequiresCurrentScope(filter)
            ? executor.QueryAsync<GetProductsRow>(QueryConsistency.Strong, "catalog.Products.Page", dataSql, Bind(filter), cancellationToken)
            : executor.QueryAsync<GetProductsRow>(QueryConsistency.Eventual, "catalog.Products.Page", dataSql, Bind(filter), cancellationToken);
    }

    public Task<IReadOnlyList<StorefrontOrderRow>> LoadRankingRowsAsync(
        ProductListingFilter filter, bool verifiedIds, CancellationToken cancellationToken)
    {
        string sql = verifiedIds ? ProductCatalogSql.VerifiedLightSql : ProductCatalogSql.ScopedLightSql;
        return RequiresCurrentScope(filter)
            ? executor.QueryAsync<StorefrontOrderRow>(QueryConsistency.Strong, "catalog.Products.Ranking", sql, Bind(filter), cancellationToken)
            : executor.QueryAsync<StorefrontOrderRow>(QueryConsistency.Eventual, "catalog.Products.Ranking", sql, Bind(filter), cancellationToken);
    }

    public Task<IReadOnlyList<GetProductsRow>> LoadRankedPageAsync(
        ProductListingFilter filter, bool verifiedIds, CancellationToken cancellationToken)
    {
        string sql = verifiedIds ? ProductCatalogSql.VerifiedDataSql : ProductCatalogSql.ScopedDataSql;
        return RequiresCurrentScope(filter)
            ? executor.QueryAsync<GetProductsRow>(QueryConsistency.Strong, "catalog.Products.RankedPage", sql, Bind(filter), cancellationToken)
            : executor.QueryAsync<GetProductsRow>(QueryConsistency.Eventual, "catalog.Products.RankedPage", sql, Bind(filter), cancellationToken);
    }

    public async Task<IReadOnlyList<GetProductsRow>> LoadActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        string sql =
            $"""
            SELECT
                p.[Id] AS {nameof(GetProductsRow.Id)},
                p.[Name] AS {nameof(GetProductsRow.Name)},
                p.[BrandId] AS {nameof(GetProductsRow.BrandId)},
                p.[TaxRateId] AS {nameof(GetProductsRow.TaxRateId)},
                p.[Unit] AS {nameof(GetProductsRow.Unit)},
                p.[MinOrderQuantity] AS {nameof(GetProductsRow.MinOrderQuantity)},
                p.[MaxOrderQuantity] AS {nameof(GetProductsRow.MaxOrderQuantity)},
                p.[PackSize] AS {nameof(GetProductsRow.PackSize)},
                p.[PiecesPerCarton] AS {nameof(GetProductsRow.PiecesPerCarton)},
                p.[BasePrice] AS {nameof(GetProductsRow.BasePrice)},
                p.[IsActive] AS {nameof(GetProductsRow.IsActive)},
                p.[IsFeatured] AS {nameof(GetProductsRow.IsFeatured)},
                p.[SortOrder] AS {nameof(GetProductsRow.SortOrder)},
                p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)},
                p.[VendorID] AS {nameof(GetProductsRow.VendorId)}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @Ids
            """;

        return await executor.QueryAsync<GetProductsRow>(QueryConsistency.Strong, "catalog.Products.ActiveByIds",
            sql, new { Ids = ids }, cancellationToken);
    }

    public Task<ProductCardReadData> LoadListingCardsAsync(Guid userId, Guid[] ids, Guid[] brandIds,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
            FROM [catalog].Brands
            WHERE @HasBrands = 1 AND Id IN @BrandIds;

            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @ProductIds;

            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories;

            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1;

            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @ProductIds AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC;

            SELECT ProductId
            FROM [catalog].WishlistItems
            WHERE @HasUser = 1 AND UserId = @UserId AND ProductId IN @ProductIds;
            """;

        return executor.QueryBatchAsync(QueryConsistency.Eventual, "catalog.Products.ListingCards", sql,
            new
            {
                HasBrands = brandIds.Length > 0 ? 1 : 0,
                BrandIds = brandIds.Length > 0 ? brandIds : [Guid.Empty],
                ProductIds = ids,
                HasUser = userId != Guid.Empty ? 1 : 0,
                UserId = userId
            },
            CardMapping, cancellationToken);
    }

    private static bool RequiresCurrentScope(ProductListingFilter filter) =>
        filter.RequiresCurrentScope || filter.Storefront is not null || filter.VisitorProductIds is not null;

    private static object Bind(ProductListingFilter filter) => new
    {
        HasSearch = filter.Normalized.Length > 0 ? 1 : 0,
        SkuPrefix = filter.Normalized.ToUpperInvariant(),
        BarcodePrefix = filter.Normalized,
        filter.Normalized,
        filter.RawTerm,
        UseContains = filter.Normalized.Length >= 4 ? 1 : 0,
        HasCategory = filter.CategoryIds is not null ? 1 : 0,
        CategoryIds = JsonIds(filter.CategoryIds),
        HasBrandIds = filter.BrandIds.Length > 0 ? 1 : 0,
        BrandIds = JsonIds(filter.BrandIds),
        HasVendorIds = filter.VendorIds.Length > 0 ? 1 : 0,
        VendorIds = JsonIds(filter.VendorIds),
        StoreBranchProductIds = JsonIds(filter.StoreProductIds),
        HasVisitorProducts = filter.VisitorProductIds is null ? 0 : 1,
        VisitorProductIds = JsonIds(filter.VisitorProductIds),
        HasSection = filter.SectionProductIds is null ? 0 : 1,
        SectionProductIds = JsonIds(filter.SectionProductIds),
        HasDiscountedSection = filter.DiscountedIds is null ? 0 : 1,
        DiscountedProductIds = JsonIds(filter.DiscountedIds),
        SortByPrice = filter.SortByPrice ? 1 : 0,
        SortPriceDescending = filter.SortPriceDescending ? 1 : 0,
        filter.Offset,
        filter.PageSize,
        ApplyAudience = filter.Storefront is null ? 0 : 1,
        CustomerCategoryIds = JsonIds(filter.Storefront?.CustomerCategoryIds),
        StoreCategoryIds = JsonIds(filter.Storefront?.StoreCategoryIds)
    };

    private static string JsonIds(IEnumerable<Guid>? ids) =>
        JsonSerializer.Serialize((ids ?? []).Where(id => id != Guid.Empty).Distinct());
}
