using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;

internal sealed class GetBrandsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetBrandsQuery, PaginatedResult<BrandItemResponse>>
{
    public async Task<Result<PaginatedResult<BrandItemResponse>>> Handle(
        GetBrandsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [catalog].Brands AS b
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR b.Name LIKE '%' + @Search + '%'
                OR b.Slug LIKE '%' + @Search + '%'
                OR b.LatinName LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND b.SearchName LIKE '%' + @Normalized + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new { Search = term, Normalized = normalized });

        string dataSql =
            $"""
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
            {baseSql}
            ORDER BY b.Priority ASC, b.Name ASC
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

        List<BrandRow> rows = (await connection.QueryAsync<BrandRow>(dataSql, parameters)).AsList();
        var items = rows.Select(x => new BrandItemResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.LatinName,
            storage.ToPublicPath(x.ImagePath),
            x.Priority,
            x.IsActive,
            x.IsFavourite,
            x.CreatedAtUtc,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PaginatedResult<BrandItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record BrandRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
