using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;

namespace OrderPro.Modules.Identity.Application.Session.Commands.SwitchBusinessContext;

internal sealed class SwitchBusinessContextCommandHandler(
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IUserCommandRepository users,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SwitchBusinessContextCommand>
{
    public async Task<Result> Handle(
        SwitchBusinessContextCommand request,
        CancellationToken cancellationToken)
    {
        string? externalSessionId = request.ExternalSessionId?.Trim();
        if (string.IsNullOrWhiteSpace(externalSessionId))
        {
            return Result.Failure(SessionErrors.NotFound);
        }

        global::OrderPro.Modules.Identity.Domain.Sessions.Session? session =
            await sessions.GetByExternalSessionIdAsync(externalSessionId, cancellationToken);
        if (session is null || session.UserId != request.UserId)
        {
            return Result.Failure(SessionErrors.NotFound);
        }

        if (session.Status is not SessionStatus.Active and not SessionStatus.PendingDeviceValidation)
        {
            return Result.Failure(SessionErrors.NotActive);
        }

        DateTime now = clock.UtcNow;
        session.SetBusinessContext(request.CustomerId, request.StoreId, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        User? user = await users.GetByIdAsync(request.UserId, cancellationToken);
        await SessionDeviceBinder.CacheBoundAsync(
            sessionCache,
            session,
            user?.SecurityStamp ?? Guid.Empty,
            now,
            cancellationToken);

        return Result.Success();
    }
}
