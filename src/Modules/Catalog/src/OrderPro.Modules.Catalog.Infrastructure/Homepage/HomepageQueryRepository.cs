using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage.GetHomepageQueryHandler;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Homepage.Queries;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

namespace OrderPro.Modules.Catalog.Infrastructure.Homepage;

internal sealed class HomepageQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IHomepageQueryRepository
{
    public async Task<(int TotalCount, List<SectionRow> Items)> GetAdminHomepageSectionsAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].HomepageSections AS s
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR s.Title LIKE '%' + @Search + '%'
                OR s.DisplayType LIKE '%' + @Search + '%'
            """;

        string dataSql =
            $"""
            SELECT
                s.Id,
                s.Title,
                s.DisplayType,
                s.MaxProducts,
                s.IsActive,
                s.StartsAtUtc,
                s.EndsAtUtc,
                s.RowVersion
            {baseSql}
            ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        (int totalCount, IReadOnlyList<SectionRow> items) = await executor.QueryPageAsync<SectionRow>(
            QueryConsistency.Eventual, "catalog.GetAdminHomepageSections", $"SELECT COUNT(*) {baseSql};" + dataSql, parameters, cancellationToken);
        var rows = items.ToList();

        return (totalCount, rows);
    }

    public async Task<(int TotalCount, List<GetAdminHomepageSectionProductsQueryHandler.Row> Items)> GetAdminHomepageSectionProductsAsync(string term, Guid? sectionId, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].HomepageSectionProducts AS sp
            INNER JOIN [catalog].HomepageSections AS s ON s.Id = sp.SectionId
            INNER JOIN [catalog].Products AS p ON p.Id = sp.ProductId
            WHERE
                (@SectionId IS NULL OR sp.SectionId = @SectionId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR s.Title LIKE '%' + @Search + '%'
                    OR p.Name LIKE '%' + @Search + '%'
                    OR p.Sku LIKE '%' + @Search + '%'
                )
            """;

        var filter = new
        {
            SectionId = sectionId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        string dataSql =
            $"""
            SELECT
                sp.Id,
                s.Title,
                p.Id AS ProductId,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            {baseSql}
            ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC, sp.SortOrder ASC, p.Name ASC, p.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        (int totalCount, IReadOnlyList<GetAdminHomepageSectionProductsQueryHandler.Row> items) = await executor.QueryPageAsync<GetAdminHomepageSectionProductsQueryHandler.Row>(
            QueryConsistency.Eventual, "catalog.GetAdminHomepageSectionProducts", $"SELECT COUNT(*) {baseSql};" + dataSql, filter, cancellationToken);
        var rows = items.ToList();

        return (totalCount, rows);
    }

    public Task<(GetAdminHomepageSectionQueryHandler.SectionRow? Section, IReadOnlyList<HomepageSectionNamedRef> Products, IReadOnlyList<GetAdminHomepageSectionQueryHandler.AudienceRow> Audiences)>
        LoadAdminSectionAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.Title,
                s.DisplayType,
                s.MaxProducts,
                s.CategoryId,
                c.Name AS CategoryName,
                s.SortOrder,
                s.IsActive,
                s.StartsAtUtc,
                s.EndsAtUtc,
                s.CreatedAtUtc,
                s.UpdatedAtUtc,
                s.RowVersion
            FROM [catalog].HomepageSections AS s
            LEFT JOIN [catalog].Categories AS c ON c.Id = s.CategoryId
            WHERE s.Id = @Id;

            SELECT
                p.Id,
                p.Name
            FROM [catalog].HomepageSectionProducts AS sp
            INNER JOIN [catalog].Products AS p ON p.Id = sp.ProductId
            WHERE sp.SectionId = @Id
            ORDER BY sp.SortOrder ASC, p.Name ASC;

            SELECT Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId = @Id;
            """;

        return executor.QueryDetailAsync<GetAdminHomepageSectionQueryHandler.SectionRow, HomepageSectionNamedRef, GetAdminHomepageSectionQueryHandler.AudienceRow>(
            QueryConsistency.Eventual, "catalog.Homepage.AdminSection", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<ActiveSectionRow>> LoadActiveSectionsAsync(DateTime now, CancellationToken cancellationToken)
    {
        const string sectionSql =
            """
            SELECT Id, Title, DisplayType, CategoryId, SortOrder, MaxProducts, StartsAtUtc, EndsAtUtc
            FROM [catalog].HomepageSections
            WHERE IsActive = 1
                AND (StartsAtUtc IS NULL OR StartsAtUtc <= @Now)
                AND (EndsAtUtc IS NULL OR EndsAtUtc >= @Now)
            ORDER BY SortOrder ASC, Title ASC, Id ASC;
            """;

        return executor.QueryAsync<ActiveSectionRow>(QueryConsistency.Eventual, "catalog.Homepage.LoadActiveSectionsAsync", sectionSql,
            new { Now = now }, cancellationToken);
    }

    public Task<IReadOnlyList<RestrictionRow>> LoadSectionRestrictionsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string restrictionSql =
            """
            SELECT SectionId, Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId IN @Ids
            """;

        return executor.QueryAsync<RestrictionRow>(QueryConsistency.Eventual, "catalog.Homepage.LoadSectionRestrictionsAsync", restrictionSql,
            new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<CuratedRow>> LoadCuratedProductsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string curatedSql =
            """
            SELECT SectionId, ProductId, SortOrder
            FROM [catalog].HomepageSectionProducts
            WHERE SectionId IN @Ids
            """;

        return executor.QueryAsync<CuratedRow>(QueryConsistency.Eventual, "catalog.Homepage.LoadCuratedProductsAsync", curatedSql,
            new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryTreeRow>> LoadActiveCategoryTreeAsync(CancellationToken cancellationToken)
    {
        const string treeSql = "SELECT Id, ParentId, Slug FROM [catalog].Categories WHERE IsActive = 1";

        return executor.QueryAsync<CategoryTreeRow>(QueryConsistency.Eventual, "catalog.Homepage.LoadActiveCategoryTreeAsync", treeSql,
            null, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryProductRow>> LoadCategoryProductsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string productLinkSql =
            """
            SELECT DISTINCT [ProductId], [CategoryId]
            FROM [catalog].ProductCategories
            WHERE CategoryId IN @Ids
            """;

        return executor.QueryAsync<CategoryProductRow>(QueryConsistency.Eventual, "catalog.Homepage.LoadCategoryProductsAsync", productLinkSql,
            new { Ids = ids }, cancellationToken);
    }
}
