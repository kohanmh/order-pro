using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;

internal sealed class GetAdminBrandsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBrandsQuery, PaginatedResult<BrandAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<BrandAdminListItemResponse>>> Handle(
        GetAdminBrandsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, new { Search = term, Normalized = normalized }, cancellationToken: cancellationToken));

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

        List<BrandListRow> rows = (await connection.QueryAsync<BrandListRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        List<BrandAdminListItemResponse> items =
        [
            .. rows.Select(x => new BrandAdminListItemResponse(
                x.Id,
                x.Name,
                x.Slug,
                x.LatinName,
                storage.ToPublicPath(x.ImagePath),
                x.Priority,
                x.IsActive,
                x.IsFavourite,
                Convert.ToBase64String(x.RowVersion)))
        ];

        return new PaginatedResult<BrandAdminListItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record BrandListRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        byte[] RowVersion);
}
