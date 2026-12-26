using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;

internal sealed class GetUserRolesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUserRolesQuery, IReadOnlyList<UserRoleResponse>>
{
    public async Task<Result<IReadOnlyList<UserRoleResponse>>> Handle(
        GetUserRolesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string userSql =
            """
            SELECT u.Id
            FROM [identity].Users AS u
            WHERE u.Id = @UserId;
            """;

        Guid? userId = await connection.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(userSql, new { request.UserId }, cancellationToken: cancellationToken));

        if (userId is null)
        {
            return Result.Failure<IReadOnlyList<UserRoleResponse>>(UserErrors.NotFound(request.UserId));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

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

        List<UserRoleResponse> roles =
            (await connection.QueryAsync<UserRoleResponse>(
                new CommandDefinition(rolesSql, new { request.UserId, Search = search }, cancellationToken: cancellationToken)))
            .AsList();

        return roles;
    }
}
