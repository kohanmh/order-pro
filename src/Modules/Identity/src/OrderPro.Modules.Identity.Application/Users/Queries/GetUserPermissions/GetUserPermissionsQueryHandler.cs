using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

internal sealed class GetUserPermissionsQueryHandler(IDbConnectionFactory dbConnectionFactory, ICacheService cacheService)
    : IQueryHandler<GetUserPermissionsQuery, PermissionsResponse>
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    public async Task<Result<PermissionsResponse>> Handle(
        GetUserPermissionsQuery request,
        CancellationToken cancellationToken)
    {
        string cacheKey = UserPermissionCache.Key(request.IdentityId);

        PermissionsResponse? cached =
            await cacheService.GetAsync<PermissionsResponse>(cacheKey, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            $"""
             SELECT DISTINCT
                 u.Id AS {nameof(UserPermission.UserId)},
                 p.Name AS {nameof(UserPermission.Permission)}
             FROM [identity].Users u
             JOIN [identity].UserRoles ur ON ur.UserId = u.Id
             JOIN [identity].RolePermissions rp ON rp.RoleId = ur.RoleId
             JOIN [identity].Permissions p ON p.Id = rp.PermissionId
             WHERE u.IdentityId = @IdentityId
             """;

        List<UserPermission> permissions = (await connection.QueryAsync<UserPermission>(sql, request)).AsList();

        PermissionsResponse response;
        if (permissions.Count > 0)
        {
            response = new PermissionsResponse(permissions[0].UserId, permissions.Select(p => p.Permission).ToHashSet());
        }
        else
        {
            const string userSql =
                """
                SELECT u.Id
                FROM [identity].Users u
                WHERE u.IdentityId = @IdentityId
                """;

            Guid? userId = await connection.QuerySingleOrDefaultAsync<Guid?>(userSql, request);
            if (userId is null)
            {
                return Result.Failure<PermissionsResponse>(UserErrors.NotFound(request.IdentityId));
            }

            response = new PermissionsResponse(userId.Value, []);
        }

        await cacheService.SetAsync(cacheKey, response, CacheDuration, cancellationToken);

        return response;
    }

    internal sealed class UserPermission
    {
        internal Guid UserId { get; init; }

        internal string Permission { get; init; }
    }
}
