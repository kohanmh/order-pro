using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;

namespace OrderPro.Modules.Identity.Application.Sessions;

/// <summary>
/// After SQL revoke + SaveChanges: drop Redis session keys and deny-list Keycloak <c>sid</c>
/// so the next Bearer request fails in <c>AccessTokenValidator</c>.
/// </summary>
internal static class UserSessionTerminator
{
    public static void RevokeAll(
        IEnumerable<global::OrderPro.Modules.Identity.Domain.Sessions.Session> sessions,
        SessionRevocationReason reason,
        DateTime now)
    {
        foreach (global::OrderPro.Modules.Identity.Domain.Sessions.Session session in sessions)
        {
            session.Revoke(reason, now);
        }
    }

    public static async Task PublishAsync(
        ISessionCache sessionCache,
        IRevokedSessionStore revokedSessions,
        Guid userId,
        IReadOnlyList<global::OrderPro.Modules.Identity.Domain.Sessions.Session> sessions,
        Guid? securityStamp,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (sessions.Count == 0)
        {
            if (securityStamp is Guid stamp)
            {
                await AuthSessionFactory.TryInvalidateUserSessionsAsync(
                    sessionCache,
                    userId,
                    Array.Empty<Guid>(),
                    stamp,
                    cancellationToken);
            }

            return;
        }

        List<(string Sid, TimeSpan Ttl)> denyList = [];
        foreach (global::OrderPro.Modules.Identity.Domain.Sessions.Session session in sessions)
        {
            string? sid = session.ExternalSessionId;
            if (string.IsNullOrWhiteSpace(sid))
            {
                try
                {
                    SessionCacheEntry? cached = await sessionCache.GetAsync(session.Id, cancellationToken);
                    sid = cached?.ExternalSessionId;
                }
                catch
                {
                    // Redis is complementary.
                }
            }

            if (string.IsNullOrWhiteSpace(sid))
            {
                continue;
            }

            TimeSpan ttl = session.ExpiresAt > now
                ? session.ExpiresAt - now
                : TimeSpan.FromHours(1);
            denyList.Add((sid.Trim(), ttl));
        }

        Guid[] sessionIds = [.. sessions.Select(session => session.Id)];
        await AuthSessionFactory.TryInvalidateUserSessionsAsync(
            sessionCache,
            userId,
            sessionIds,
            securityStamp,
            cancellationToken);

        foreach ((string sid, TimeSpan ttl) in denyList)
        {
            await revokedSessions.RevokeSessionAsync(sid, ttl, cancellationToken);
        }
    }
}
