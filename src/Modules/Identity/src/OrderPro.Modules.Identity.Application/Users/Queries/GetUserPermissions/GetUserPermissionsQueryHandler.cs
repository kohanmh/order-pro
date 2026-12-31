using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.BuildingBlocks.Application.Caching;

using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

internal sealed class GetUserPermissionsQueryHandler(IUserLookupQueryRepository queries, ICacheService cacheService)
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



        var permissions = (await queries.GetPermissionsAsync(request.IdentityId, cancellationToken)).ToList();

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
