using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Brands.Queries;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;
using OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

namespace OrderPro.Modules.Catalog.Infrastructure.Brands;

internal sealed class BrandQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IBrandQueryRepository
{
    public async Task<(int TotalCount, List<GetBrandsQueryHandler.BrandRow> Items)> GetBrandsAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].Brands AS b
            WHERE b.IsActive = 1
                AND
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR b.[Name] LIKE '%' + @Search + '%'
                    OR b.[Slug] LIKE '%' + @Search + '%'
                    OR b.[LatinName] LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND b.SearchName LIKE '%' + @Normalized + '%')
                )
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                b.[Id] AS {nameof(GetBrandsQueryHandler.BrandRow.Id)},
                b.[Name] AS {nameof(GetBrandsQueryHandler.BrandRow.Name)},
                b.[Slug] AS {nameof(GetBrandsQueryHandler.BrandRow.Slug)},
                b.[LatinName] AS {nameof(GetBrandsQueryHandler.BrandRow.LatinName)},
                b.[ImagePath] AS {nameof(GetBrandsQueryHandler.BrandRow.ImagePath)},
                b.[IsFavourite] AS {nameof(GetBrandsQueryHandler.BrandRow.IsFavourite)}
            {baseSql}
            ORDER BY b.[IsFavourite] DESC, b.[Priority] ASC, b.[Name] ASC, b.[Id] ASC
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

        (int totalCount, IReadOnlyList<GetBrandsQueryHandler.BrandRow> items) = await executor.QueryPageAsync<GetBrandsQueryHandler.BrandRow>(
            QueryConsistency.Eventual, "catalog.GetBrands",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public async Task<(int TotalCount, List<GetAdminBrandsQueryHandler.BrandListRow> Items)> GetAdminBrandsAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].Brands AS b
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR b.[Name] LIKE '%' + @Search + '%'
                OR b.[Slug] LIKE '%' + @Search + '%'
                OR b.[LatinName] LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND b.[SearchName] LIKE '%' + @Normalized + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                b.[Id],
                b.[Name],
                b.[Slug],
                b.[LatinName],
                b.[ImagePath],
                b.[Priority],
                b.[IsActive],
                b.[IsFavourite],
                b.[RowVersion]
            {baseSql}
            ORDER BY b.[Name] ASC, b.[Id] ASC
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

        (int totalCount, IReadOnlyList<GetAdminBrandsQueryHandler.BrandListRow> items) = await executor.QueryPageAsync<GetAdminBrandsQueryHandler.BrandListRow>(
            QueryConsistency.Eventual, "catalog.GetAdminBrands",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public async Task<GetAdminBrandQueryHandler.BrandDetailRow?> GetAdminBrandAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                b.Id,
                b.Name,
                b.Slug,
                b.LatinName,
                b.ImagePath,
                b.Priority,
                b.IsActive,
                b.IsFavourite,
                b.CreatedAtUtc,
                b.RowVersion
            FROM [catalog].Brands AS b
            WHERE b.Id = @Id;
            """;

        GetAdminBrandQueryHandler.BrandDetailRow? row = await executor.QuerySingleOrDefaultAsync<GetAdminBrandQueryHandler.BrandDetailRow>(
            QueryConsistency.Eventual, "catalog.GetAdminBrand",
            sql, new { Id = id }, cancellationToken);

        return row;
    }

    public async Task<List<SearchBrandsQueryHandler.BrandRow>> SearchBrandsAsync(string? search, string normalized, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(SearchBrandsQueryHandler.BrandRow.Id)},
                b.[Name] AS {nameof(SearchBrandsQueryHandler.BrandRow.Name)},
                b.[Slug] AS {nameof(SearchBrandsQueryHandler.BrandRow.Slug)},
                b.[CreatedAtUtc] AS {nameof(SearchBrandsQueryHandler.BrandRow.CreatedAtUtc)}
            FROM [catalog].Brands AS b
            WHERE b.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[Slug]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[LatinName]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@Normalized <> N'' AND b.[SearchName] LIKE N'%' + @Normalized + N'%')
                  )
              AND (
                    @CreatedAt IS NULL
                    OR b.[CreatedAtUtc] < @CreatedAt
                    OR (
                        b.[CreatedAtUtc] = @CreatedAt
                        AND b.[Id] < @Id
                    )
                  )
            ORDER BY
                b.[CreatedAtUtc] DESC,
                b.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        var parameters = new
        {
            Search = search,
            Normalized = normalized,
            CreatedAt = createdAt,
            Id = id,
            Take = take
        };

        var items = (await executor.QueryAsync<SearchBrandsQueryHandler.BrandRow>(
            QueryConsistency.Eventual, "catalog.SearchBrands",
            sql, parameters, cancellationToken))
            .ToList();

        return items;
    }
}
