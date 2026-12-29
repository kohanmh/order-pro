using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.List;

internal sealed class GetRolesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRolesQuery, PaginatedResult<RoleItemResponse>>
{
    public async Task<Result<PaginatedResult<RoleItemResponse>>> Handle(
        GetRolesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        string countSql = $"SELECT COUNT(DISTINCT r.Id) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
             SELECT
                 r.[Id] AS {nameof(RoleRow.Id)},
                 r.[Name] AS {nameof(RoleRow.Name)},
                 r.[IsActive] AS {nameof(RoleRow.IsActive)},
                 COUNT(ur.[UserId]) AS {nameof(RoleRow.UserCount)},
                 r.[Application] AS {nameof(RoleRow.Application)},
                 r.[IsSystemic] AS {nameof(RoleRow.IsSystemic)}
             {baseSql}
             GROUP BY r.[Id], r.[Name], r.[IsActive], r.[Application], r.[IsSystemic]
             ORDER BY r.[Name] ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };

        List<RoleItemResponse> items =
            (await connection.QueryAsync<RoleRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken)))
            .Select(row => new RoleItemResponse(
                row.Id,
                row.Name,
                row.IsActive,
                row.UserCount,
                DisplayName((ApplicationType)row.Application),
                row.IsSystemic))
            .AsList();

        var pagedData = new PaginatedResult<RoleItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }

    private static string DisplayName(ApplicationType type) => type switch
    {
        ApplicationType.Admin => "ادمین",
        ApplicationType.Customer => "مشتری",
        ApplicationType.Visitor => "ویزیتور",
        ApplicationType.Driver => "راننده",
        ApplicationType.All => "همه",
        _ => type.ToString()
    };

    private sealed record RoleRow(
        int Id,
        string Name,
        bool IsActive,
        int UserCount,
        int Application,
        bool IsSystemic);
}
