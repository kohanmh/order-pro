using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LogoutUser;

internal sealed class LogoutUserCommandHandler(
    IIdentityProviderService identityProviderService,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IHashingService hashingService,
    ICacheService cacheService,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<LogoutUserCommand>
{
    public async Task<Result> Handle(LogoutUserCommand request, CancellationToken cancellationToken)
    {
        string? identityId = TryReadSubject(request.AccessToken) ?? TryReadSubject(request.RefreshToken);

        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            string hash = hashingService.Hash(request.RefreshToken);
            global::OrderPro.Modules.Identity.Domain.Sessions.Session? session =
                await sessions.GetByRefreshTokenHashAsync(hash, cancellationToken);
            if (session is not null)
            {
                Guid userId = session.UserId;
                Guid sessionId = session.Id;
                session.Revoke(SessionRevocationReason.Logout, clock.UtcNow);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await AuthSessionFactory.TryInvalidateSessionAsync(
                    sessionCache,
                    userId,
                    sessionId,
                    cancellationToken);
            }
        }

        Result logout = await identityProviderService.LogoutUserAsync(
            request.ClientId,
            request.RefreshToken,
            request.AccessToken,
            cancellationToken);
        if (logout.IsFailure)
        {
            return logout;
        }

        if (!string.IsNullOrWhiteSpace(identityId))
        {
            await cacheService.RemoveAsync(UserPermissionCache.Key(identityId), cancellationToken);
        }

        return Result.Success();
    }

    private static string? TryReadSubject(string? token)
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

            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            return document.RootElement.TryGetProperty("sub", out JsonElement subject)
                ? subject.GetString()
                : null;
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
