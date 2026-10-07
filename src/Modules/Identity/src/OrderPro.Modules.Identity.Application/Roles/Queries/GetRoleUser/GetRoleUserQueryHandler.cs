using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUser;

internal sealed class GetRoleUserQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRoleUserQuery, IReadOnlyList<RoleUserResponse>>
{
    public async Task<Result<IReadOnlyList<RoleUserResponse>>> Handle(
        GetRoleUserQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string roleSql =
            """
            SELECT r.Id
            FROM [identity].Roles AS r
            WHERE r.Id = @Id;
            """;

        int? roleId = await connection.QuerySingleOrDefaultAsync<int?>(
            new CommandDefinition(roleSql, new { request.Id }, cancellationToken: cancellationToken));

        if (roleId is null)
        {
            return Result.Failure<IReadOnlyList<RoleUserResponse>>(RoleErrors.NotFound(request.Id));
        }

        const string usersSql =
            """
            SELECT
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.Mobile,
                CASE u.Status
                    WHEN 0 THEN 'Pending'
                    WHEN 1 THEN 'Active'
                    WHEN 2 THEN 'Suspended'
                    ELSE 'Unknown'
                END AS Status
            FROM [identity].UserRoles AS ur
            INNER JOIN [identity].Users AS u ON u.Id = ur.UserId
            WHERE ur.RoleId = @Id
            ORDER BY u.LastName ASC, u.FirstName ASC;
            """;

        List<RoleUserResponse> users =
            (await connection.QueryAsync<RoleUserResponse>(
                new CommandDefinition(usersSql, new { request.Id }, cancellationToken: cancellationToken)))
            .AsList();

        return users;
    }
}
