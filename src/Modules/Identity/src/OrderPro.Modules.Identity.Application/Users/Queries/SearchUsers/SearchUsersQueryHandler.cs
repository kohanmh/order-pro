using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;

internal sealed class SearchUsersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchUsersQuery, SearchUsersResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchUsersResponse>> Handle(
        SearchUsersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = UserSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchUsersResponse>(UserErrors.InvalidCursor);
        }

        Result<int?> application = ParseApplication(request.Role);
        if (application.IsFailure)
        {
            return Result.Failure<SearchUsersResponse>(application.Error);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                u.[Id],
                u.[FirstName],
                u.[LastName],
                u.[CreatedAt]
            FROM [identity].Users AS u
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(u.[FirstName]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(u.[LastName]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(u.[Email]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(u.[Mobile]) LIKE N'%' + LOWER(@Search) + N'%'
                )
                AND (
                    @CreatedAt IS NULL
                    OR u.[CreatedAt] < @CreatedAt
                    OR (
                        u.[CreatedAt] = @CreatedAt
                        AND u.[Id] < @Id
                    )
                )
                AND (
                    @Application IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM [identity].UserRoles AS ur
                        INNER JOIN [identity].Roles AS r ON r.Id = ur.RoleId
                        WHERE ur.UserId = u.Id
                          AND (
                              r.Application = @Application
                              OR r.Application = @AllApplication
                          )
                    )
                )
            ORDER BY
                u.[CreatedAt] DESC,
                u.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        DateTime? createdAt = request.All ? null : cursor?.CreatedAt;
        Guid? id = request.All ? null : cursor?.Id;

        List<UserRow> items = (await connection.QueryAsync<UserRow>(
            new CommandDefinition(
                sql,
                new
                {
                    search,
                    createdAt,
                    id,
                    application = application.Value,
                    allApplication = (int)ApplicationType.All,
                    take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchUsersResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        UserRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new UserSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchUsersResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchUserResponse Map(UserRow row)
    {
        string name = $"{row.FirstName} {row.LastName}".Trim();
        return new SearchUserResponse(row.Id, name);
    }

    private static Result<int?> ParseApplication(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return Result.Success<int?>(null);
        }

        return role.Trim().ToLowerInvariant() switch
        {
            "admin" => (int)ApplicationType.Admin,
            "customer" => (int)ApplicationType.Customer,
            "driver" => (int)ApplicationType.Driver,
            "visitor" => (int)ApplicationType.Visitor,
            _ => Result.Failure<int?>(UserErrors.InvalidSearchRole)
        };
    }

    private sealed record UserRow(Guid Id, string FirstName, string LastName, DateTime CreatedAt);
}
