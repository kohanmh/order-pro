using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;

internal sealed class SearchVerificationPoliciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchVerificationPoliciesQuery, SearchVerificationPoliciesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVerificationPoliciesResponse>> Handle(
        SearchVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VerificationPolicySearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVerificationPoliciesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.[Id],
                p.[Name],
                p.[CreatedAtUtc]
            FROM [fieldsales].VisitVerificationPolicies AS p
            WHERE (
                    @Search IS NULL
                    OR LOWER(p.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        p.[CreatedAtUtc] = @CreatedAtUtc
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<PolicyRow> items = (await connection.QueryAsync<PolicyRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchVerificationPoliciesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        PolicyRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VerificationPolicySearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchVerificationPoliciesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVerificationPolicyResponse Map(PolicyRow row) => new(row.Id, row.Name);

    private sealed record PolicyRow(Guid Id, string Name, DateTime CreatedAtUtc);
}
