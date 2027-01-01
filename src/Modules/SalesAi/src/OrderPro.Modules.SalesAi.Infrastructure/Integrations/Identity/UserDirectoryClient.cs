using Microsoft.AspNetCore.Http;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class UserDirectoryClient(IIdentityUserDirectoryApi directory, IHttpContextAccessor context) : IUserDirectoryClient
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. userIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || context.HttpContext is not { User.Identity.IsAuthenticated: true } request ||
            !request.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return new Dictionary<Guid, string>();
        }

        IReadOnlyDictionary<Guid, IdentityUserLookup> rows = await directory.GetUsersByIdsAsync(ids, cancellationToken);
        return rows.ToDictionary(pair => pair.Key, pair => $"{pair.Value.FirstName} {pair.Value.LastName}".Trim());
    }
}