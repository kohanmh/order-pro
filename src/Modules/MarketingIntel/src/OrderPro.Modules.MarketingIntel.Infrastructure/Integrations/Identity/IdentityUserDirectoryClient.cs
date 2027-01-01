using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class IdentityUserDirectoryClient(IIdentityUserDirectoryApi directory, IHttpContextAccessor context) : IUserDirectoryClient
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. userIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || context.HttpContext is not { User.Identity.IsAuthenticated: true } request ||
            string.IsNullOrWhiteSpace(request.Request.Headers.Authorization.ToString()))
        {
            return new Dictionary<Guid, string>();
        }

        IReadOnlyDictionary<Guid, IdentityUserLookup> rows = await directory.GetUsersByIdsAsync(ids, cancellationToken);
        return rows.ToDictionary(pair => pair.Key, pair => $"{pair.Value.FirstName} {pair.Value.LastName}".Trim());
    }
}