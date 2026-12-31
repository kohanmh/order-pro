using Microsoft.AspNetCore.Http;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.FieldSales.Infrastructure.Identity;

internal sealed class UserDirectoryClient(IIdentityUserDirectoryApi directory, IHttpContextAccessor context) : IUserDirectoryClient
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds, string accessToken, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. userIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken) ||
            context.HttpContext is not { User.Identity.IsAuthenticated: true })
        {
            return new Dictionary<Guid, string>();
        }

        IReadOnlyDictionary<Guid, IdentityUserLookup> rows = await directory.GetUsersByIdsAsync(ids, cancellationToken);
        return rows.ToDictionary(pair => pair.Key, pair => $"{pair.Value.FirstName} {pair.Value.LastName}".Trim());
    }
}