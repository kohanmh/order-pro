using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Categories.Queries;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetRootCategories;

namespace OrderPro.Modules.Catalog.Infrastructure.Categories;

internal sealed class CategoryQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : ICategoryQueryRepository
{
    public async Task<List<GetAdminCategoriesQueryHandler.CategoryRow>> GetAdminCategoriesAsync(CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                c.[Id]         AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.Id)},
                c.[Name]       AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.Name)},
                c.[Slug]       AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.Slug)},
                c.[ParentId]   AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.ParentId)},
                c.[ImagePath]  AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.ImagePath)},
                c.[IsActive]   AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.IsActive)},
                c.[RowVersion] AS {nameof(GetAdminCategoriesQueryHandler.CategoryRow.RowVersion)}
            FROM [catalog].[Categories] AS c
            ORDER BY c.[SortOrder] ASC, c.[Name] ASC;
            """;

        var rows = (await executor.QueryAsync<GetAdminCategoriesQueryHandler.CategoryRow>(
            QueryConsistency.Eventual, "catalog.GetAdminCategories",
            sql, null, cancellationToken)).ToList();

        return rows;
    }

    public async Task<List<AllCategoryResponse>> GetAllCategoriesAsync(Guid? parentId, string? search, CancellationToken cancellationToken)
    {

        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                c.[Slug],
                c.[ParentId],
                c.[ImagePath]
            FROM [catalog].Categories AS c
            WHERE c.[IsActive] = 1
              AND (
                    (@ParentId IS NULL AND c.[ParentId] IS NULL)
                    OR (@ParentId IS NOT NULL AND c.[ParentId] = @ParentId)
                  )
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.[Slug]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY c.[Name] ASC, c.[Id] ASC;
            """;

        var items = (await executor.QueryAsync<AllCategoryResponse>(
            QueryConsistency.Eventual, "catalog.GetAllCategories",
            sql, new { ParentId = parentId, Search = search }, cancellationToken))
            .ToList();

        return items;
    }

    public async Task<List<GetCategoriesByIdsQueryHandler.CategoryLookupRow>> GetCategoriesByIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                CASE
                    WHEN p.[Id] IS NULL
                        OR p.[Id] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.[Id]
                END AS ParentId,
                p.[Name] AS ParentName,
                CASE
                    WHEN gp.[Id] IS NULL
                        OR gp.[Id] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE gp.[Id]
                END AS GrandparentId,
                gp.[Name] AS GrandparentName
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.[Id] = c.[ParentId]
            LEFT JOIN [catalog].Categories AS gp ON gp.[Id] = p.[ParentId]
            WHERE c.[Id] IN @Ids;
            """;

        var rows = (await executor.QueryAsync<GetCategoriesByIdsQueryHandler.CategoryLookupRow>(
            QueryConsistency.Eventual, "catalog.GetCategoriesByIds",
            sql, new { Ids = ids }, cancellationToken))
            .ToList();

        return rows;
    }

    public async Task<(int TotalCount, List<GetRootCategoriesQueryHandler.CategoryRow> Items)> GetRootCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].Categories AS c
            WHERE
                c.ParentId IS NULL
                AND c.IsActive = 1
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR c.Name LIKE '%' + @Search + '%'
                    OR c.Slug LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND c.SearchName LIKE '%' + @Normalized + '%'))
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Name,
                c.Slug,
                c.ParentId,
                c.ImagePath,
                c.IsActive,
                c.RowVersion
            {baseSql}
            ORDER BY c.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Normalized = normalized,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        (int totalCount, IReadOnlyList<GetRootCategoriesQueryHandler.CategoryRow> items) = await executor.QueryPageAsync<GetRootCategoriesQueryHandler.CategoryRow>(
            QueryConsistency.Eventual, "catalog.GetRootCategories",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public async Task<(int TotalCount, List<GetCategoriesQueryHandler.CategoryRow> Items)> GetCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].Categories AS c
            WHERE
                c.IsActive = 1
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR c.Name LIKE '%' + @Search + '%'
                    OR c.Slug LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND c.SearchName LIKE '%' + @Normalized + '%'))
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                c.[Slug],
                c.[ParentId],
                c.[ImagePath],
                c.[TaxRateId],
                c.[IsActive],
                c.[RowVersion]
            {baseSql}
            ORDER BY c.[Name] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Normalized = normalized,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        (int totalCount, IReadOnlyList<GetCategoriesQueryHandler.CategoryRow> items) = await executor.QueryPageAsync<GetCategoriesQueryHandler.CategoryRow>(
            QueryConsistency.Eventual, "catalog.GetCategories",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public Task<(GetAdminCategoryQueryHandler.CategoryRow? Header, IReadOnlyList<GetAdminCategoryQueryHandler.RestrictionRow> Children, IReadOnlyList<GetAdminCategoryQueryHandler.RestrictionRow> Related)>
        LoadAdminCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                c.[Id] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.Id)},
                c.[Name] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.Name)},
                c.[Slug] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.Slug)},
                CASE
                    WHEN c.[ParentId] IS NULL
                        OR c.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE c.[ParentId]
                END AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.ParentId)},
                p.[Name] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.ParentName)},
                CASE
                    WHEN p.[ParentId] IS NULL
                        OR p.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.[ParentId]
                END AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.GrandparentId)},
                gp.[Name] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.GrandparentName)},
                c.[ImagePath] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.ImagePath)},
                c.[SortOrder] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.SortOrder)},
                c.[TaxRateId] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.TaxRateId)},
                t.[Name] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.TaxName)},
                t.[Percent] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.TaxPercent)},
                c.[IsActive] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.IsActive)},
                c.[CreatedAtUtc] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.CreatedAtUtc)},
                c.[RowVersion] AS {nameof(GetAdminCategoryQueryHandler.CategoryRow.RowVersion)}
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.[Id] = c.[ParentId]
            LEFT JOIN [catalog].Categories AS gp ON gp.[Id] = p.[ParentId]
            LEFT JOIN [catalog].TaxRates AS t ON t.[Id] = c.[TaxRateId]
            WHERE c.[Id] = @Id;

            SELECT
                [CategoryId],
                [Kind],
                [MethodId]
            FROM [catalog].CategoryMethodRestrictions
            WHERE [CategoryId] = @Id AND [Kind] = @PaymentKind;

            SELECT
                [CategoryId],
                [Kind],
                [MethodId]
            FROM [catalog].CategoryMethodRestrictions
            WHERE [CategoryId] = @Id AND [Kind] = @DeliveryKind;
            """;

        return executor.QueryDetailAsync<GetAdminCategoryQueryHandler.CategoryRow, GetAdminCategoryQueryHandler.RestrictionRow, GetAdminCategoryQueryHandler.RestrictionRow>(
            QueryConsistency.Eventual, "catalog.Category.AdminDetail", sql,
            new { Id = id, PaymentKind = nameof(CatalogMethodKind.Payment), DeliveryKind = nameof(CatalogMethodKind.Delivery) },
            cancellationToken);
    }
}
