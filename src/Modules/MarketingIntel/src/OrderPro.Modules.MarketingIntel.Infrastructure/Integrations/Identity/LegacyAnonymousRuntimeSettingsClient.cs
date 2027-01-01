// The legacy background request sent no Authorization to an authenticated endpoint.
// Preserve its effective fallback rather than silently granting the background caller new access.
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class LegacyAnonymousRuntimeSettingsClient : IRuntimeSettingsClient
{
    public Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default) =>
        Task.FromResult(fallback);
}