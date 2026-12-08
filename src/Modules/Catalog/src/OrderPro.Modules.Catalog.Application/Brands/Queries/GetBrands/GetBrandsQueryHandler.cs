using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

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
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new { Search = term, Normalized = normalized }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                b.[Id] AS {nameof(BrandRow.Id)},
                b.[Name] AS {nameof(BrandRow.Name)},
                b.[Slug] AS {nameof(BrandRow.Slug)},
                b.[LatinName] AS {nameof(BrandRow.LatinName)},
                b.[ImagePath] AS {nameof(BrandRow.ImagePath)},
                b.[IsFavourite] AS {nameof(BrandRow.IsFavourite)}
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

        List<BrandRow> rows = (await connection.QueryAsync<BrandRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        var items = rows.Select(x => new BrandItemResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.LatinName,
            storage.ToPublicPath(x.ImagePath),
            x.IsFavourite)).ToList();

        return new PaginatedResult<BrandItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record BrandRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        bool IsFavourite);
}
