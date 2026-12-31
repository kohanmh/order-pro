using OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Users.Queries;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Queries;

internal sealed class UserLookupQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IUserLookupQueryRepository
{
    public Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
             SELECT
                 Id AS {nameof(UserResponse.Id)},
                 FirstName AS {nameof(UserResponse.FirstName)},
                 LastName AS {nameof(UserResponse.LastName)},
                 Mobile AS {nameof(UserResponse.Mobile)},
                 Username AS {nameof(UserResponse.Username)},
                 Email AS {nameof(UserResponse.Email)},
                 Position AS {nameof(UserResponse.Position)},
                 EmailVerified AS {nameof(UserResponse.EmailVerified)},
                 MobileVerified AS {nameof(UserResponse.MobileVerified)},
                 CASE [Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserResponse.Status)}]
             FROM [identity].Users
             WHERE id = @UserId
             """;
        return executor.QuerySingleOrDefaultAsync<UserResponse>(QueryConsistency.Strong, "identity.UserLookup.GetUserAsync", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<IReadOnlyList<string>> GetPermissionsAsync(string identityId, CancellationToken cancellationToken)
    {
        const string sql =
            """
             SELECT DISTINCT
                 p.[Name] AS Permission
             FROM [identity].[UserRoles] ur
             JOIN [identity].[RolePermissions] rp ON rp.[RoleId] = ur.[RoleId]
             JOIN [identity].[Permissions] p ON p.[Id] = rp.[PermissionId]
             WHERE ur.[UserId] = @UserId
             """;
        return executor.QueryAsync<string>(QueryConsistency.Strong, "identity.UserLookup.GetPermissionsAsync", sql, new { UserId = identityId }, cancellationToken);
    }

    public Task<IReadOnlyList<UserLookupResponse>> GetUsersByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                u.Id AS {nameof(UserLookupResponse.Id)},
                u.FirstName AS {nameof(UserLookupResponse.FirstName)},
                u.LastName AS {nameof(UserLookupResponse.LastName)},
                u.Mobile AS {nameof(UserLookupResponse.Mobile)}
            FROM [identity].Users AS u
            WHERE u.[Id] IN @Ids;
            """;
        return executor.QueryAsync<UserLookupResponse>(QueryConsistency.Strong, "identity.UserLookup.GetUsersByIdsAsync", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<UserSummaryResponse?> GetSummaryAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                u.[Id] AS {nameof(UserSummaryResponse.Id)},
                u.[FirstName] AS {nameof(UserSummaryResponse.FirstName)},
                u.[LastName] AS {nameof(UserSummaryResponse.LastName)},
                CASE u.[Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserSummaryResponse.Status)}]
            FROM [identity].[Users] AS u
            WHERE u.[Id] = @UserId;
            """;
        return executor.QuerySingleOrDefaultAsync<UserSummaryResponse>(QueryConsistency.Strong, "identity.UserLookup.GetSummaryAsync", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> SearchIdsAsync(string term, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) u.[Id]
            FROM [identity].Users AS u
            WHERE
                LOWER(u.[FirstName]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(u.[LastName]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(CONCAT(u.[FirstName], N' ', u.[LastName])) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(u.[Mobile]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), u.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC, u.[Id] ASC;
            """;
        return executor.QueryAsync<Guid>(QueryConsistency.Eventual, "identity.UserLookup.SearchIdsAsync", sql, new { Search = term }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<UserItemResponse> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [identity].Users AS u
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(u.Username) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.Mobile) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.FirstName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.LastName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Email, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                    LIKE '%' + LOWER(@Search) + '%'
                OR (
                    CASE u.[Status]
                        WHEN 0 THEN N'در انتظار تایید'
                        WHEN 1 THEN N'فعال'
                        WHEN 2 THEN N'غیر فعال'
                        ELSE N'Unknown'
                    END
                ) LIKE N'%' + @Search + N'%'
            """;
        string dataSql =
            $"""
            SELECT
            u.[Id] AS {nameof(UserItemResponse.Id)},
            u.[FirstName] AS {nameof(UserItemResponse.FirstName)},
            u.[LastName] AS {nameof(UserItemResponse.LastName)},
            u.[Email] AS {nameof(UserItemResponse.Email)},
            u.[Mobile] AS {nameof(UserItemResponse.Mobile)},
            CASE u.[Status]
                WHEN 0 THEN N'در انتظار تایید'
                WHEN 1 THEN N'فعال'
                WHEN 2 THEN N'غیر فعال'
                ELSE N'Unknown'
            END AS Status,
            u.[CreatedAt] AS {nameof(UserItemResponse.CreatedAt)}
            {baseSql}
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.QueryPageAsync<UserItemResponse>(QueryConsistency.Eventual, "identity.UserLookup.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<Guid?> FindIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string userSql =
            """
            SELECT u.Id
            FROM [identity].Users AS u
            WHERE u.Id = @UserId;
            """;
        return executor.QuerySingleOrDefaultAsync<Guid?>(QueryConsistency.Strong, "identity.UserLookup.FindIdAsync", userSql, new { UserId = userId }, cancellationToken);
    }

    public Task<IReadOnlyList<UserRoleResponse>> GetUserRolesAsync(Guid userId, string? search, CancellationToken cancellationToken)
    {
        const string rolesSql =
            """
            SELECT
                r.Id,
                r.Name,
                CASE
                    WHEN r.IsActive = 1 THEN 'Active'
                    ELSE 'Inactive'
                END AS Status
            FROM [identity].UserRoles AS ur
            INNER JOIN [identity].Roles AS r ON r.Id = ur.RoleId
            WHERE ur.UserId = @UserId
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(16), r.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(r.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(CASE WHEN r.IsActive = 1 THEN N'Active' ELSE N'Inactive' END) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (r.IsActive = 1 AND N'فعال' LIKE N'%' + @Search + N'%')
                    OR (r.IsActive = 0 AND N'غیرفعال' LIKE N'%' + @Search + N'%')
                  )
            ORDER BY r.Name ASC;
            """;
        return executor.QueryAsync<UserRoleResponse>(QueryConsistency.Strong, "identity.UserLookup.GetUserRolesAsync", rolesSql, new { UserId = userId, Search = search }, cancellationToken);
    }

    public Task<IReadOnlyList<UserRow>> SearchUsersAsync(string? search, DateTime? createdAt, Guid? id, int? application, int allApplication, int take, CancellationToken cancellationToken)
    {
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
        return executor.QueryAsync<UserRow>(QueryConsistency.Eventual, "identity.UserLookup.SearchUsersAsync", sql, new { search, createdAt, id, application, allApplication, take }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        executor.QueryAsync<Guid>(QueryConsistency.Strong, "identity.UserLookup.GetCategoryIdsAsync",
            "SELECT CategoryId FROM [identity].UserProductCategories WHERE UserId = @UserId;",
            new { UserId = userId }, cancellationToken);
}
