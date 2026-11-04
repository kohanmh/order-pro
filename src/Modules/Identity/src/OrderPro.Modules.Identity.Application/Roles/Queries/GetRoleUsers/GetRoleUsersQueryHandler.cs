using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

internal sealed class GetRoleUserQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRoleUserQuery, IReadOnlyList<RoleUserResponse>>
{
    public async Task<Result<IReadOnlyList<RoleUserResponse>>> Handle(
        GetRoleUserQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string usersSql =
            """
            SELECT
                u.[Id],
                u.[FirstName],
                u.[LastName],
                u.[Email],
                u.[Mobile],
                CASE u.[Status]
                    WHEN 0 THEN 'Pending'
                    WHEN 1 THEN 'Active'
                    WHEN 2 THEN 'Suspended'
                    ELSE 'Unknown'
                END AS Status
            FROM [identity].[UserRoles] AS ur
            INNER JOIN [identity].[Users] AS u ON u.Id = ur.UserId
            WHERE ur.[RoleId] = @Id
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC;
            """;

        List<RoleUserResponse> users =
            (await connection.QueryAsync<RoleUserResponse>(new CommandDefinition(usersSql, new { request.Id }, cancellationToken: cancellationToken)))
            .AsList();

        return users;
    }
}
