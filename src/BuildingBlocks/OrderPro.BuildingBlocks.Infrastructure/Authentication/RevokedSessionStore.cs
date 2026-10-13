using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;

namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

internal sealed class RevokedSessionStore(ICacheService cache) : IRevokedSessionStore
{
    private const string SessionPrefix = "auth:revoked-sid:";
    private const string TokenPrefix = "auth:revoked-jti:";

    public Task RevokeSessionAsync(string sessionId, TimeSpan duration, CancellationToken cancellationToken = default) =>
        cache.SetAsync(SessionPrefix + sessionId, true, Normalize(duration), cancellationToken);

    public Task RevokeTokenAsync(string tokenId, TimeSpan duration, CancellationToken cancellationToken = default) =>
        cache.SetAsync(TokenPrefix + tokenId, true, Normalize(duration), cancellationToken);

    public async Task<bool> IsSessionRevokedAsync(string sessionId, CancellationToken cancellationToken = default) =>
        await cache.GetAsync<bool?>(SessionPrefix + sessionId, cancellationToken) == true;

    public async Task<bool> IsTokenRevokedAsync(string tokenId, CancellationToken cancellationToken = default) =>
        await cache.GetAsync<bool?>(TokenPrefix + tokenId, cancellationToken) == true;

    private static TimeSpan Normalize(TimeSpan duration) =>
        duration <= TimeSpan.Zero ? TimeSpan.FromHours(1) : duration;
}
