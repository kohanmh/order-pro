using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

internal sealed class SearchBrandsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchBrandsQuery, SearchBrandsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchBrandsResponse>> Handle(
        SearchBrandsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = BrandSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchBrandsResponse>(BrandErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        string normalized = PersianSearchNormalizer.NormalizeCollapsed(search ?? string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(BrandRow.Id)},
                b.[Name] AS {nameof(BrandRow.Name)},
                b.[Slug] AS {nameof(BrandRow.Slug)},
                b.[CreatedAtUtc] AS {nameof(BrandRow.CreatedAtUtc)}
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
            CreatedAt = request.All ? null : cursor?.CreatedAt,
            Id = request.All ? null : cursor?.Id,
            Take = request.All ? MaxLimit : limit + 1
        };

        List<BrandRow> items = (await connection.QueryAsync<BrandRow>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken)))
            .AsList();

        return Page(items, request.All, limit);
    }

    private static SearchBrandsResponse Page(List<BrandRow> items, bool all, int limit)
    {
        if (all)
        {
            return new SearchBrandsResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        BrandRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new BrandSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchBrandsResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchBrandResponse Map(BrandRow row) => new(row.Id, row.Name, row.Slug);

    private sealed record BrandRow(Guid Id, string Name, string Slug, DateTime CreatedAtUtc);
}
