using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Common;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

internal sealed class GetUserPermissionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUserPermissionsQuery, PermissionsResponse>
{
    public async Task<Result<PermissionsResponse>> Handle(
        GetUserPermissionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            $"""
             SELECT DISTINCT
                 u.Id AS {nameof(UserPermission.UserId)},
                 p.Name AS {nameof(UserPermission.Permission)}
             FROM {DatabaseObjects.UsersTable} u
             JOIN {DatabaseObjects.UserRolesTable} ur ON ur.UserId = u.Id
             JOIN {DatabaseObjects.RolePermissionsTable} rp ON rp.RoleId = ur.RoleId
             JOIN {DatabaseObjects.PermissionsTable} p ON p.Id = rp.PermissionId
             WHERE u.IdentityId = @IdentityId
             """;

        List<UserPermission> permissions = (await connection.QueryAsync<UserPermission>(sql, request)).AsList();

        if (!permissions.Any())
        {
            return Result.Failure<PermissionsResponse>(UserErrors.NotFound(request.IdentityId));
        }

        return new PermissionsResponse(permissions[0].UserId, permissions.Select(p => p.Permission).ToHashSet());
    }

    internal sealed class UserPermission
    {
        internal Guid UserId { get; init; }

        internal string Permission { get; init; }
    }
}
