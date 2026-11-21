using FluentValidation;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Session.Commands.RevokeAdminSession;

public sealed record RevokeAdminSessionCommand(Guid SessionId) : ICommand;

internal sealed class RevokeAdminSessionCommandValidator : AbstractValidator<RevokeAdminSessionCommand>
{
    public RevokeAdminSessionCommandValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
    }
}

internal sealed class RevokeAdminSessionCommandHandler(
    ISessionRepository sessions,
    IUserRepository users,
    IIdentityProviderService identityProviderService,
    ISessionCache sessionCache,
    IRevokedSessionStore revokedSessions,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RevokeAdminSessionCommand>
{
    public async Task<Result> Handle(RevokeAdminSessionCommand request, CancellationToken cancellationToken)
    {
        global::OrderPro.Modules.Identity.Domain.Sessions.Session? session =
            await sessions.GetAsync(request.SessionId, cancellationToken);
        if (session is null)
        {
            return Result.Failure(SessionErrors.NotFound);
        }

        string? externalSessionId = session.ExternalSessionId;
        if (string.IsNullOrWhiteSpace(externalSessionId))
        {
            try
            {
                SessionCacheEntry? cached = await sessionCache.GetAsync(session.Id, cancellationToken);
                externalSessionId = cached?.ExternalSessionId;
            }
            catch
            {
                // Redis is complementary; fall back to Keycloak user logout.
            }
        }

        User? user = await users.GetAsync(session.UserId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(user?.IdentityId))
        {
            Result keycloak = await identityProviderService.RevokeExternalSessionAsync(
                user.IdentityId,
                externalSessionId,
                cancellationToken);
            if (keycloak.IsFailure)
            {
                return keycloak;
            }
        }

        DateTime now = clock.UtcNow;
        Guid userId = session.UserId;
        Guid sessionId = session.Id;
        TimeSpan denyTtl = session.ExpiresAt > now
            ? session.ExpiresAt - now
            : TimeSpan.FromHours(1);

        session.Revoke(SessionRevocationReason.AdminRevoked, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await AuthSessionFactory.TryInvalidateSessionAsync(
            sessionCache,
            userId,
            sessionId,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(externalSessionId))
        {
            await revokedSessions.RevokeSessionAsync(externalSessionId.Trim(), denyTtl, cancellationToken);
        }

        return Result.Success();
    }
}
