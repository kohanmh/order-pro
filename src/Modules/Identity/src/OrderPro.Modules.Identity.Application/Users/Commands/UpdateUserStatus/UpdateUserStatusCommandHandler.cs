using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUserStatus;

internal sealed class UpdateUserStatusCommandHandler(
    IUserCommandRepository userRepository,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IRevokedSessionStore revokedSessions,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateUserStatusCommand>
{
    public async Task<Result> Handle(
        UpdateUserStatusCommand request,
        CancellationToken cancellationToken)
    {
        User? user = await userRepository.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        UserStatus previous = user.Status;
        DateTime now = dateTimeProvider.UtcNow;
        Result status = user.SetStatus(request.Status, now);
        if (status.IsFailure)
        {
            return status;
        }

        bool mustForceRelogin = previous == UserStatus.Active && request.Status != UserStatus.Active;
        IReadOnlyList<global::OrderPro.Modules.Identity.Domain.Sessions.Session> activeSessions =
            Array.Empty<global::OrderPro.Modules.Identity.Domain.Sessions.Session>();

        if (mustForceRelogin)
        {
            user.RotateSecurityStamp(now);
            activeSessions = await sessions.ListActiveByUserAsync(user.Id, cancellationToken);
            UserSessionTerminator.RevokeAll(
                activeSessions,
                SessionRevocationReason.AdminRevoked,
                now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (mustForceRelogin)
        {
            await UserSessionTerminator.PublishAsync(
                sessionCache,
                revokedSessions,
                user.Id,
                activeSessions,
                user.SecurityStamp,
                now,
                cancellationToken);
        }

        return Result.Success();
    }
}
