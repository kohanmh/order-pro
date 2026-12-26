using OrderPro.Modules.Customers.Domain.StoreCategories;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

internal sealed class GetAllStoreCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllStoreCategoriesQuery, StoreCategorySearchResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<StoreCategorySearchResponse>> Handle(
        GetAllStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = StoreCategorySearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<StoreCategorySearchResponse>(StoreCategoryErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                sc.[Id],
                sc.[Name],
                sc.[CreatedAt]
            FROM [customers].StoreCategories AS sc
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), sc.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAt IS NULL
                    OR sc.[CreatedAt] < @CreatedAt
                    OR (
                        sc.[CreatedAt] = @CreatedAt
                        AND sc.[Id] < @Id
                    )
                  )
            ORDER BY
                sc.[CreatedAt] DESC,
                sc.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<StoreCategoryRow> items = (await connection.QueryAsync<StoreCategoryRow>(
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
            return new StoreCategorySearchResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        StoreCategoryRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new StoreCategorySearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new StoreCategorySearchResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static StoreCategoryLookupResponse Map(StoreCategoryRow row) => new(row.Id, row.Name);

    private sealed record StoreCategoryRow(Guid Id, string Name, DateTime CreatedAt);
}
