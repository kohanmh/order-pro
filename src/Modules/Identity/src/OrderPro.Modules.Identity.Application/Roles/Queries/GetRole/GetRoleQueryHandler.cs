using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;

internal sealed class GetRoleQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRoleQuery, RoleDetailResponse>
{
    public async Task<Result<RoleDetailResponse>> Handle(GetRoleQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string roleSql =
            $"""
            SELECT
                r.[Id] AS {nameof(RoleRow.Id)},
                r.[Name] AS {nameof(RoleRow.Name)},
                r.[Application] AS {nameof(RoleRow.Application)}
            FROM [identity].Roles AS r
            WHERE r.[Id] = @Id;
            """;

        RoleRow? role = await connection.QuerySingleOrDefaultAsync<RoleRow>(
            new CommandDefinition(roleSql, new { request.Id }, cancellationToken: cancellationToken));
        if (role is null)
        {
            return Result.Failure<RoleDetailResponse>(RoleErrors.NotFound(request.Id));
        }

        // ApplicationType.All (0) = Super User: expose every permission in role details.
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

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(
                permissionsSql,
                new { request.Id, role.Application },
                cancellationToken: cancellationToken));

        int[] permissionIds = (await grid.ReadAsync<int>()).ToArray();
        RolePermissionResponse[] permissions = (await grid.ReadAsync<RolePermissionResponse>()).ToArray();

        return new RoleDetailResponse(
            role.Id,
            role.Name,
            ((ApplicationType)role.Application).ToString(),
            permissionIds,
            permissions);
    }

    private sealed record RoleRow(int Id, string Name, int Application);
}
