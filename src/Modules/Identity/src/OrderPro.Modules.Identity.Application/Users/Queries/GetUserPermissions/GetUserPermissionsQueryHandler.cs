using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Data;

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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT DISTINCT
                 p.[Name] AS {nameof(UserPermission.Permission)}
             FROM [identity].[UserRoles] ur
             JOIN [identity].[RolePermissions] rp ON rp.[RoleId] = ur.[RoleId]
             JOIN [identity].[Permissions] p ON p.[Id] = rp.[PermissionId]
             WHERE ur.[UserId] = @UserId
             """;

        List<string> permissions = (await connection.QueryAsync<string>(
           new CommandDefinition(sql, new { UserId = request.IdentityId }, cancellationToken: cancellationToken))).AsList();

        var response = new PermissionsResponse(
            Guid.Parse(request.IdentityId),
            permissions.ToHashSet());

        await cacheService.SetAsync(cacheKey, response, CacheDuration, cancellationToken);

        return response;
    }

    internal sealed class UserPermission
    {
        internal Guid UserId { get; init; }
        internal string Permission { get; init; }
    }
}
