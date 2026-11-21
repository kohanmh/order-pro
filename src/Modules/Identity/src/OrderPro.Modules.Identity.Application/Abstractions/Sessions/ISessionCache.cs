namespace OrderPro.Modules.Identity.Application.Abstractions.Sessions;

public interface ISessionCache
{
    Task CacheAfterLoginAsync(SessionCacheEntry entry, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task CacheAfterRefreshAsync(SessionCacheEntry entry, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<SessionCacheEntry?> GetAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<SessionCacheEntry?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default);

    Task InvalidateSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);

    Task InvalidateUserSessionsAsync(Guid userId, IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default);

    Task SetSecurityStampAsync(Guid userId, Guid securityStamp, CancellationToken cancellationToken = default);

    Task<Guid?> GetSecurityStampAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed record SessionCacheEntry(
    Guid SessionId,
    Guid UserId,
    Guid? DeviceId,
    string ClientType,
    string Status,
    DateTime ExpiresAt,
    Guid SecurityStamp,
    string? ExternalSessionId = null,
    string? AppClient = null,
    Guid? CustomerId = null,
    Guid? StoreId = null);
