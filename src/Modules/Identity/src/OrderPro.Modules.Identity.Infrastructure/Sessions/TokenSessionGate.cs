using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions;

/// <summary>
/// Gates Bearer requests against the Redis session written at login
/// (<see cref="ISessionCache.CacheAfterLoginAsync"/>), keyed by Keycloak <c>sid</c>.
/// Admin revoke deletes that key and marks SQL status Revoked — the next request fails here.
/// </summary>
internal sealed class TokenSessionGate(ISessionCache sessionCache) : ITokenSessionGate
{
    public async Task<TokenSessionEvaluation> EvaluateAsync(
        string? externalSessionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalSessionId))
        {
            return TokenSessionEvaluation.Deny("The session identifier is missing.");
        }

        SessionCacheEntry? entry = await sessionCache.GetByExternalSessionIdAsync(
            externalSessionId.Trim(),
            cancellationToken);
        if (entry is null)
        {
            return TokenSessionEvaluation.Deny("The session is no longer active.");
        }

        if (!IsUsableStatus(entry.Status))
        {
            return TokenSessionEvaluation.Deny("The session has been revoked.");
        }

        Guid? currentStamp = await sessionCache.GetSecurityStampAsync(entry.UserId, cancellationToken);
        if (currentStamp is Guid stamp
            && stamp != Guid.Empty
            && entry.SecurityStamp != Guid.Empty
            && stamp != entry.SecurityStamp)
        {
            return TokenSessionEvaluation.Deny("The security stamp is no longer valid.");
        }

        return TokenSessionEvaluation.Allow(
            entry.SecurityStamp != Guid.Empty
                ? entry.SecurityStamp
                : currentStamp ?? Guid.Empty);
    }

    private static bool IsUsableStatus(string status) =>
        status is nameof(SessionStatus.Active) or nameof(SessionStatus.PendingDeviceValidation);
}
