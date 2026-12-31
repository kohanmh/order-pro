using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;

namespace OrderPro.Modules.Identity.Application.Sessions;

/// <summary>
/// Links the caller's current SQL session to a registered <c>Devices.Id</c>
/// (<see cref="Session.BindDevice"/> → Active + DeviceId).
/// Persist with <c>SaveChanges</c>, then refresh Redis via <see cref="CacheBoundAsync"/>.
/// </summary>
internal static class SessionDeviceBinder
{
    public static async Task<global::OrderPro.Modules.Identity.Domain.Sessions.Session?> TryBindAsync(
        ISessionCommandRepository sessions,
        Guid userId,
        Guid deviceId,
        string? externalSessionId,
        DateTime now,
        CancellationToken cancellationToken,
        AppClient? appClient = null)
    {
        if (userId == Guid.Empty || deviceId == Guid.Empty)
        {
            return null;
        }

        global::OrderPro.Modules.Identity.Domain.Sessions.Session? session =
            await ResolveSessionAsync(sessions, userId, externalSessionId, appClient, cancellationToken);
        if (session is null || session.UserId != userId)
        {
            return null;
        }

        Result bound = session.BindDevice(deviceId, now);
        return bound.IsSuccess ? session : null;
    }

    public static async Task CacheBoundAsync(
        ISessionCache sessionCache,
        global::OrderPro.Modules.Identity.Domain.Sessions.Session session,
        Guid securityStamp,
        DateTime now,
        CancellationToken cancellationToken)
    {
        TimeSpan ttl = session.ExpiresAt > now
            ? session.ExpiresAt - now
            : TimeSpan.FromMinutes(1);
        await AuthSessionFactory.TryCacheLoginAsync(
            sessionCache,
            session,
            securityStamp,
            ttl,
            cancellationToken);
    }

    private static async Task<global::OrderPro.Modules.Identity.Domain.Sessions.Session?> ResolveSessionAsync(
        ISessionCommandRepository sessions,
        Guid userId,
        string? externalSessionId,
        AppClient? appClient,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(externalSessionId))
        {
            global::OrderPro.Modules.Identity.Domain.Sessions.Session? byExternal =
                await sessions.GetByExternalSessionIdAsync(externalSessionId.Trim(), cancellationToken);
            if (byExternal is not null
                && byExternal.UserId == userId
                && byExternal.Status is SessionStatus.Active or SessionStatus.PendingDeviceValidation
                && (appClient is null || byExternal.AppClient == appClient))
            {
                return byExternal;
            }
        }

        IReadOnlyList<global::OrderPro.Modules.Identity.Domain.Sessions.Session> active =
            await sessions.ListActiveByUserAsync(userId, cancellationToken);

        // Prefer the caller's AppClient when ExternalSessionId was missing — never bind a
        // Customer device onto an active Sales session (or the reverse).
        IEnumerable<global::OrderPro.Modules.Identity.Domain.Sessions.Session> scoped = active;
        if (appClient is AppClient client)
        {
            scoped = active.Where(item => item.AppClient == client);
        }

        global::OrderPro.Modules.Identity.Domain.Sessions.Session[] candidates = scoped.ToArray();
        if (candidates.Length == 0)
        {
            return null;
        }

        return candidates
            .Where(item => item.DeviceId is null)
            .OrderByDescending(item => item.LastActivityAt ?? item.CreatedAt)
            .FirstOrDefault()
            ?? candidates
                .OrderByDescending(item => item.LastActivityAt ?? item.CreatedAt)
                .FirstOrDefault();
    }
}
