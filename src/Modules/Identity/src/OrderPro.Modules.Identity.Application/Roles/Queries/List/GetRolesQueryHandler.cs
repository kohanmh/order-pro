using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.List;

internal sealed class GetRolesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRolesQuery, PaginatedResult<RoleItemResponse>>
{
    public async Task<Result<PaginatedResult<RoleItemResponse>>> Handle(
        GetRolesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string baseSql =
             $"""
            FROM [identity].Roles AS r
            LEFT JOIN [identity].UserRoles AS ur ON r.Id = ur.RoleId
            WHERE (@Search IS NULL OR @Search = '' OR LOWER(r.Name) LIKE '%' + LOWER(@Search) + '%')
            """;

        string countSql = $"SELECT COUNT(DISTINCT r.Id) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = request.SearchTerm });

        string dataSql =
            $"""
             SELECT
                 r.Id,
                 r.Name,
                 r.IsActive,
                 COUNT(ur.UserId) AS UserCount,
                 r.Application,
                 r.IsSystemic
             {baseSql}
             GROUP BY r.Id, r.Name, r.IsActive, r.Application, r.IsSystemic
             ORDER BY r.Name ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new { Search = request.SearchTerm, Offset = (page - 1) * pageSize, PageSize = pageSize };

        List<RoleItemResponse> items =
            (await connection.QueryAsync<RoleListRow>(dataSql, parameters))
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

    private sealed record RoleListRow(
        int Id,
        string Name,
        bool IsActive,
        int UserCount,
        int Application,
        bool IsSystemic);
}
