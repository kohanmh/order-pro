using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Sessions;

internal static class AuthSessionFactory
{
    public static Result<(global::OrderPro.Modules.Identity.Domain.Sessions.Session Session, TimeSpan Ttl)> Start(
        User user,
        UserLoginResponse login,
        string clientId,
        IHashingService hashingService,
        DateTime now,
        string? ipAddress = null,
        string? userAgent = null)
    {
        if (string.IsNullOrWhiteSpace(login.RefreshToken))
        {
            return Result.Failure<(global::OrderPro.Modules.Identity.Domain.Sessions.Session, TimeSpan)>(
                IdentityProviderErrors.InvalidTokenResponse);
        }

        if (user.SecurityStamp == Guid.Empty)
        {
            user.RotateSecurityStamp(now);
        }

        TimeSpan refreshLifetime = SessionLifetime.ResolveRefreshLifetime(login);
        DateTime refreshExpiresAt = now.Add(refreshLifetime);
        ClientType clientType = SessionClientMapping.FromAuthClientId(clientId);
        AppClient appClient = AppClientMapping.FromAuthClientId(clientId);
        string? externalSessionId = ReadExternalSessionId(login.RefreshToken)
            ?? ReadExternalSessionId(login.AccessToken);

        Result<global::OrderPro.Modules.Identity.Domain.Sessions.Session> started =
            global::OrderPro.Modules.Identity.Domain.Sessions.Session.Start(
                user.Id,
                clientType,
                appClient,
                hashingService.Hash(login.RefreshToken),
                refreshExpiresAt,
                refreshExpiresAt,
                now,
                ipAddress,
                userAgent,
                externalSessionId);

        return started.IsFailure
            ? Result.Failure<(global::OrderPro.Modules.Identity.Domain.Sessions.Session, TimeSpan)>(started.Error)
            : (started.Value, refreshLifetime);
    }

    public static SessionCacheEntry ToCacheEntry(
        global::OrderPro.Modules.Identity.Domain.Sessions.Session session,
        Guid securityStamp) =>
        new(
            session.Id,
            session.UserId,
            session.DeviceId,
            session.ClientType.ToString(),
            session.Status.ToString(),
            session.ExpiresAt,
            securityStamp,
            session.ExternalSessionId,
            AppClientMapping.ToApiName(session.AppClient),
            session.CustomerId,
            session.StoreId);

    public static async Task TryCacheLoginAsync(
        ISessionCache sessionCache,
        global::OrderPro.Modules.Identity.Domain.Sessions.Session session,
        Guid securityStamp,
        TimeSpan ttl,
        CancellationToken cancellationToken)
    {
        try
        {
            await sessionCache.CacheAfterLoginAsync(
                ToCacheEntry(session, securityStamp),
                ttl,
                cancellationToken);
        }
        catch
        {
            // SQL is the source of truth; Redis is complementary.
        }
    }

    public static async Task TryInvalidateSessionAsync(
        ISessionCache sessionCache,
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        try
        {
            await sessionCache.InvalidateSessionAsync(userId, sessionId, cancellationToken);
        }
        catch
        {
            // SQL is the source of truth; Redis is complementary.
        }
    }

    public static async Task TryInvalidateUserSessionsAsync(
        ISessionCache sessionCache,
        Guid userId,
        IReadOnlyCollection<Guid> sessionIds,
        Guid? securityStamp,
        CancellationToken cancellationToken)
    {
        try
        {
            await sessionCache.InvalidateUserSessionsAsync(userId, sessionIds, cancellationToken);
            if (securityStamp is Guid stamp)
            {
                await sessionCache.SetSecurityStampAsync(userId, stamp, cancellationToken);
            }
        }
        catch
        {
            // SQL is the source of truth; Redis is complementary.
        }
    }

    public static string? ReadExternalSessionId(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        string[] parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            string payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = (payload.Length % 4) switch
            {
                2 => payload + "==",
                3 => payload + "=",
                _ => payload
            };

            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            if (document.RootElement.TryGetProperty("sid", out JsonElement sid)
                && sid.ValueKind == JsonValueKind.String)
            {
                string? value = sid.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            if (document.RootElement.TryGetProperty("session_state", out JsonElement sessionState)
                && sessionState.ValueKind == JsonValueKind.String)
            {
                string? value = sessionState.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
