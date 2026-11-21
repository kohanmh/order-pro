using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using StackExchange.Redis;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions;

internal sealed class SessionCache(ICacheService cache, IServiceProvider services) : ISessionCache
{
    public Task CacheAfterLoginAsync(
        SessionCacheEntry entry,
        TimeSpan ttl,
        CancellationToken cancellationToken = default) =>
        WriteAsync(entry, ttl, addToUserSet: true, cancellationToken);

    public Task CacheAfterRefreshAsync(
        SessionCacheEntry entry,
        TimeSpan ttl,
        CancellationToken cancellationToken = default) =>
        WriteAsync(entry, ttl, addToUserSet: false, cancellationToken);

    public Task<SessionCacheEntry?> GetAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default) =>
        cache.GetAsync<SessionCacheEntry>(SessionKey(sessionId), cancellationToken);

    public Task<SessionCacheEntry?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default)
    {
        string sid = externalSessionId.Trim();
        return string.IsNullOrWhiteSpace(sid)
            ? Task.FromResult<SessionCacheEntry?>(null)
            : cache.GetAsync<SessionCacheEntry>(ExternalSessionKey(sid), cancellationToken);
    }

    public async Task InvalidateSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        SessionCacheEntry? entry = await GetAsync(sessionId, cancellationToken);
        await cache.RemoveAsync(SessionKey(sessionId), cancellationToken);
        if (!string.IsNullOrWhiteSpace(entry?.ExternalSessionId))
        {
            await cache.RemoveAsync(ExternalSessionKey(entry.ExternalSessionId), cancellationToken);
        }

        await RemoveFromUserSetAsync(userId, sessionId, cancellationToken);
    }

    public async Task InvalidateUserSessionsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> sessionIds,
        CancellationToken cancellationToken = default)
    {
        foreach (Guid sessionId in sessionIds)
        {
            SessionCacheEntry? entry = await GetAsync(sessionId, cancellationToken);
            await cache.RemoveAsync(SessionKey(sessionId), cancellationToken);
            if (!string.IsNullOrWhiteSpace(entry?.ExternalSessionId))
            {
                await cache.RemoveAsync(ExternalSessionKey(entry.ExternalSessionId), cancellationToken);
            }
        }

        await cache.RemoveAsync(UserSessionsKey(userId), cancellationToken);

        IConnectionMultiplexer? redis = services.GetService<IConnectionMultiplexer>();
        if (redis is not null)
        {
            await redis.GetDatabase().KeyDeleteAsync(UserSessionsKey(userId));
        }
    }

    public Task SetSecurityStampAsync(
        Guid userId,
        Guid securityStamp,
        CancellationToken cancellationToken = default) =>
        cache.SetAsync(StampKey(userId), securityStamp, expiration: null, cancellationToken);

    public Task<Guid?> GetSecurityStampAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        cache.GetAsync<Guid?>(StampKey(userId), cancellationToken);

    private async Task WriteAsync(
        SessionCacheEntry entry,
        TimeSpan ttl,
        bool addToUserSet,
        CancellationToken cancellationToken)
    {
        await cache.SetAsync(SessionKey(entry.SessionId), entry, ttl, cancellationToken);
        await cache.SetAsync(StampKey(entry.UserId), entry.SecurityStamp, expiration: null, cancellationToken);

        if (!string.IsNullOrWhiteSpace(entry.ExternalSessionId))
        {
            await cache.SetAsync(
                ExternalSessionKey(entry.ExternalSessionId),
                entry,
                ttl,
                cancellationToken);
        }

        if (!addToUserSet)
        {
            return;
        }

        string sessionsKey = UserSessionsKey(entry.UserId);
        IConnectionMultiplexer? redis = services.GetService<IConnectionMultiplexer>();
        if (redis is not null)
        {
            await redis.GetDatabase().SetAddAsync(sessionsKey, entry.SessionId.ToString("D"));
            return;
        }

        HashSet<string> members = await cache.GetAsync<HashSet<string>>(sessionsKey, cancellationToken) ?? [];
        members.Add(entry.SessionId.ToString("D"));
        await cache.SetAsync(sessionsKey, members, expiration: null, cancellationToken);
    }

    private async Task RemoveFromUserSetAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        string sessionsKey = UserSessionsKey(userId);
        string member = sessionId.ToString("D");
        IConnectionMultiplexer? redis = services.GetService<IConnectionMultiplexer>();
        if (redis is not null)
        {
            await redis.GetDatabase().SetRemoveAsync(sessionsKey, member);
            return;
        }

        HashSet<string>? members = await cache.GetAsync<HashSet<string>>(sessionsKey, cancellationToken);
        if (members is null || !members.Remove(member))
        {
            return;
        }

        await cache.SetAsync(sessionsKey, members, expiration: null, cancellationToken);
    }

    private static string SessionKey(Guid sessionId) => $"identity:session:{sessionId:D}";

    private static string ExternalSessionKey(string externalSessionId) =>
        $"identity:external-session:{externalSessionId}";

    private static string StampKey(Guid userId) => $"identity:user:{userId:D}:security-stamp";

    private static string UserSessionsKey(Guid userId) => $"identity:user:{userId:D}:sessions";
}
