using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;

internal sealed class RevokeUserDeviceCommandHandler(
    IDeviceCommandRepository devices,
    IDeviceAccessControlCommandRepository accessControls,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IRevokedSessionStore revokedSessions,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RevokeUserDeviceCommand>
{
    public async Task<Result> Handle(RevokeUserDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetByIdAsync(request.DeviceId, cancellationToken);
        if (device is null || device.UserId != request.UserId)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        device.Deactivate(now);
        await DeviceAccessControlService.ClearIfAllowedAsync(
            accessControls,
            request.UserId,
            device.Id,
            now,
            cancellationToken);

        IReadOnlyList<global::OrderPro.Modules.Identity.Domain.Sessions.Session> activeSessions =
            await sessions.ListActiveByDeviceAsync(device.Id, cancellationToken);
        UserSessionTerminator.RevokeAll(
            activeSessions,
            SessionRevocationReason.DeviceRemoved,
            now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await UserSessionTerminator.PublishAsync(
            sessionCache,
            revokedSessions,
            request.UserId,
            activeSessions,
            securityStamp: null,
            now,
            cancellationToken);

        return Result.Success();
    }
}
