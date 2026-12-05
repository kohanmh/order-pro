using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

internal sealed class SearchCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchCustomersQuery, SearchCustomersResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchCustomersResponse>> Handle(
        SearchCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = CustomerSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchCustomersResponse>(CustomerErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                c.[CreatedAt]
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND (@Search IS NULL OR c.[Code]= @Search OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR c.[CreatedAt] < @CreatedAt
                    OR (
                        c.[CreatedAt] = @CreatedAt
                        AND c.[Id] < @Id
                    )
                  )
            ORDER BY
                c.[CreatedAt] DESC,
                c.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<CustomerRow> items = (await connection.QueryAsync<CustomerRow>(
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
            return new SearchCustomersResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        CustomerRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new CustomerSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchCustomersResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchCustomerResponse Map(CustomerRow row) => new(row.Id, row.Name);

    private sealed record CustomerRow(Guid Id, string Name, DateTime CreatedAt);
}
