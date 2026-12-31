using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RefreshToken;

internal sealed class RefreshTokenCommandHandler(
    IIdentityProviderService identityProviderService,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IUserCommandRepository users,
    IHashingService hashingService,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RefreshTokenCommand, UserLoginResponse>
{
    public async Task<Result<UserLoginResponse>> Handle(
        RefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Result.Failure<UserLoginResponse>(IdentityProviderErrors.RefreshTokenExpired);
        }

        DateTime now = clock.UtcNow;
        string presentedHash = hashingService.Hash(request.RefreshToken);
        global::OrderPro.Modules.Identity.Domain.Sessions.Session? session =
            await sessions.GetByRefreshTokenHashAsync(presentedHash, cancellationToken);
        if (session is null
            || session.Status is SessionStatus.Revoked or SessionStatus.Expired
            || session.ExpiresAt <= now
            || session.RefreshTokenExpiresAt <= now)
        {
            return Result.Failure<UserLoginResponse>(SessionErrors.NotActive);
        }

        Result<UserLoginResponse> refreshed = await identityProviderService.RefreshTokenAsync(
            request.ClientId,
            request.RefreshToken,
            cancellationToken);
        if (refreshed.IsFailure)
        {
            return refreshed;
        }

        UserLoginResponse login = refreshed.Value;
        if (string.IsNullOrWhiteSpace(login.RefreshToken))
        {
            return Result.Failure<UserLoginResponse>(IdentityProviderErrors.InvalidTokenResponse);
        }

        TimeSpan refreshLifetime = SessionLifetime.ResolveRefreshLifetime(login);
        DateTime refreshExpiresAt = now.Add(refreshLifetime);
        Result rotated = session.RotateRefreshToken(
            hashingService.Hash(login.RefreshToken),
            refreshExpiresAt,
            now);
        if (rotated.IsFailure)
        {
            return Result.Failure<UserLoginResponse>(rotated.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        User? user = await users.GetByIdAsync(session.UserId, cancellationToken);
        Guid securityStamp = user?.SecurityStamp ?? Guid.Empty;
        try
        {
            await sessionCache.CacheAfterRefreshAsync(
                AuthSessionFactory.ToCacheEntry(session, securityStamp),
                refreshLifetime,
                cancellationToken);
        }
        catch
        {
            // SQL is the source of truth; Redis is complementary.
        }

        return login;
    }
}
