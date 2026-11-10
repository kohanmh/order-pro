using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

internal sealed class SearchVendorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<SearchVendorsQuery, SearchVendorsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVendorsResponse>> Handle(
        SearchVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VendorSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVendorsResponse>(VendorErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.[Id],
                v.[Name],
                v.[ImagePath],
                v.[CreatedAtUtc]
            FROM [pricing].Vendors AS v
            WHERE v.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(v.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(v.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(v.[EconomicCode], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAt IS NULL
                    OR v.[CreatedAtUtc] < @CreatedAt
                    OR (
                        v.[CreatedAtUtc] = @CreatedAt
                        AND v.[Id] < @Id
                    )
                  )
            ORDER BY
                v.[CreatedAtUtc] DESC,
                v.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<VendorRow> items = (await connection.QueryAsync<VendorRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    CreatedAt = request.All ? null : cursor?.CreatedAt,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchVendorsResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VendorRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VendorSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchVendorsResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private SearchVendorResponse Map(VendorRow row) =>
        new(
            row.Id,
            row.Name,
            string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath));

    private sealed record VendorRow(Guid Id, string Name, string? ImagePath, DateTime CreatedAtUtc);
}
