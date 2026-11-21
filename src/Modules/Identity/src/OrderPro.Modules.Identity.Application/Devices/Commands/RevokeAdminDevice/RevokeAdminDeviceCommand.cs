using FluentValidation;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Sessions;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeAdminDevice;

public sealed record RevokeAdminDeviceCommand(Guid DeviceId) : ICommand;

internal sealed class RevokeAdminDeviceCommandValidator : AbstractValidator<RevokeAdminDeviceCommand>
{
    public RevokeAdminDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
    }
}

internal sealed class RevokeAdminDeviceCommandHandler(
    IDeviceRepository devices,
    IDeviceAccessControlRepository accessControls,
    ISessionRepository sessions,
    ISessionCache sessionCache,
    IRevokedSessionStore revokedSessions,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RevokeAdminDeviceCommand>
{
    public async Task<Result> Handle(RevokeAdminDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        device.Deactivate(now);
        await DeviceAccessControlService.ClearIfAllowedAsync(
            accessControls,
            device.UserId,
            device.Id,
            now,
            cancellationToken);

        IReadOnlyList<global::OrderPro.Modules.Identity.Domain.Sessions.Session> activeSessions =
            await sessions.ListActiveByDeviceAsync(device.Id, cancellationToken);
        UserSessionTerminator.RevokeAll(
            activeSessions,
            SessionRevocationReason.AdminRevoked,
            now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await UserSessionTerminator.PublishAsync(
            sessionCache,
            revokedSessions,
            device.UserId,
            activeSessions,
            securityStamp: null,
            now,
            cancellationToken);

        return Result.Success();
    }
}
