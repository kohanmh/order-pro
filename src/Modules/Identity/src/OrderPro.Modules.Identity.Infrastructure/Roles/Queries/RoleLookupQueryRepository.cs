using OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Roles.Queries;
using OrderPro.Modules.Identity.Application.Roles.Queries.All;

namespace OrderPro.Modules.Identity.Infrastructure.Roles.Queries;

internal sealed class RoleLookupQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IRoleLookupQueryRepository
{
    public Task<IReadOnlyList<AllRoleItemResponse>> GetAllAsync(string? search, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
                SELECT
                    Id AS  {nameof(AllRoleItemResponse.Id)},
                    Name AS  {nameof(AllRoleItemResponse.Name)}
                FROM [identity].Roles
                WHERE IsActive = 1
                  AND (
                        @Search IS NULL
                        OR CONVERT(nvarchar(16), Id) LIKE N'%' + @Search + N'%'
                        OR LOWER(Name) LIKE N'%' + LOWER(@Search) + N'%'
                      )
            """;
        return executor.QueryAsync<AllRoleItemResponse>(QueryConsistency.Eventual, "identity.RoleLookup.GetAllAsync", sql, new { Search = search }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<RoleUserResponse> Items)> GetRoleUsersPageAsync(int roleId, string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string fromAndWhere =
            """
            FROM [identity].[UserRoles] AS ur
            INNER JOIN [identity].[Users] AS u ON u.Id = ur.UserId
            WHERE ur.[RoleId] = @RoleId
              AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR LOWER(u.FirstName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(u.LastName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                        LIKE '%' + LOWER(@Search) + '%'
                    OR CONVERT(nvarchar(36), u.Id) LIKE '%' + @Search + '%'
                    OR (
                        CASE u.[Status]
                            WHEN 0 THEN N'در انتظار تایید'
                            WHEN 1 THEN N'فعال'
                            WHEN 2 THEN N'غیر فعال'
                            ELSE N'Unknown'
                        END
                    ) LIKE N'%' + @Search + N'%'
                  )
            """;
        string dataSql =
            $"""
            SELECT
                u.[Id] AS {nameof(RoleUserResponse.Id)},
                u.[FirstName] AS {nameof(RoleUserResponse.FirstName)},
                u.[LastName] AS {nameof(RoleUserResponse.LastName)},
                CASE u.[Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(RoleUserResponse.Status)}]
            {fromAndWhere}
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        string countSql = $"SELECT COUNT(*) {fromAndWhere};";
        return executor.QueryPageAsync<RoleUserResponse>(QueryConsistency.Eventual, "identity.RoleLookup.GetRoleUsersPageAsync", countSql + "\n" + dataSql, new { RoleId = roleId, Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<RoleListRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
             $"""
            FROM [identity].Roles AS r
            LEFT JOIN [identity].UserRoles AS ur ON r.Id = ur.RoleId
            WHERE (
                @Search IS NULL
                OR @Search = ''
                OR LOWER(r.Name) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(10), r.Application) LIKE '%' + @Search + '%'
                OR LOWER(CASE r.Application
                    WHEN 0 THEN N'All'
                    WHEN 1 THEN N'Admin'
                    WHEN 2 THEN N'Customer'
                    WHEN 3 THEN N'Visitor'
                    WHEN 4 THEN N'Driver'
                    ELSE N''
                END) LIKE '%' + LOWER(@Search) + '%'
                OR CASE r.Application
                    WHEN 0 THEN N'همه'
                    WHEN 1 THEN N'ادمین'
                    WHEN 2 THEN N'مشتری'
                    WHEN 3 THEN N'ویزیتور'
                    WHEN 4 THEN N'راننده'
                    ELSE N''
                END LIKE N'%' + @Search + N'%'
            )
            """;
        string dataSql =
            $"""
             SELECT
                 r.[Id] AS {nameof(RoleListRow.Id)},
                 r.[Name] AS {nameof(RoleListRow.Name)},
                 r.[IsActive] AS {nameof(RoleListRow.IsActive)},
                 COUNT(ur.[UserId]) AS {nameof(RoleListRow.UserCount)},
                 r.[Application] AS {nameof(RoleListRow.Application)},
                 r.[IsSystemic] AS {nameof(RoleListRow.IsSystemic)}
             {baseSql}
             GROUP BY r.[Id], r.[Name], r.[IsActive], r.[Application], r.[IsSystemic]
             ORDER BY r.[Name] ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;
        string countSql = $"SELECT COUNT(DISTINCT r.Id) {baseSql};";
        return executor.QueryPageAsync<RoleListRow>(QueryConsistency.Eventual, "identity.RoleLookup.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<RoleRow?> GetDetailAsync(int id, CancellationToken cancellationToken)
    {
        const string roleSql =
            $"""
            SELECT
                r.[Id] AS {nameof(RoleRow.Id)},
                r.[Name] AS {nameof(RoleRow.Name)},
                r.[Application] AS {nameof(RoleRow.Application)}
            FROM [identity].Roles AS r
            WHERE r.[Id] = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<RoleRow>(QueryConsistency.Strong, "identity.RoleLookup.GetDetailAsync", roleSql, new { Id = id }, cancellationToken);
    }

    public Task<(int[] PermissionIds, RolePermissionResponse[] Permissions)> GetDetailPermissionsAsync(int id, int application, CancellationToken cancellationToken)
    {
        string permissionsSql =
            $"""
            SELECT
                rp.[PermissionId] AS {nameof(RolePermissionResponse.Id)}
            FROM [identity].[RolePermissions] AS rp
            WHERE rp.[RoleId] = @Id
            ORDER BY rp.[PermissionId];

            SELECT
                p.[Id] AS {nameof(RolePermissionResponse.Id)},
                p.[Name] AS {nameof(RolePermissionResponse.Name)}
            FROM [identity].[Permissions] AS p
            WHERE @Application = 0
               OR p.[Application] = @Application
            ORDER BY p.[Id];
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "identity.RoleLookup.GetDetailPermissionsAsync", permissionsSql, new { Id = id, Application = application }, QueryResultSet.Read<int>().Then(QueryResultSet.Read<RolePermissionResponse>()).Select(rows => (rows.First.ToArray(), rows.Next.ToArray())), cancellationToken);
    }
}
