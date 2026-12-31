using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;
using OrderPro.Modules.Identity.Application.Sessions;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ValidateDevice;

internal sealed class ValidateDeviceCommandHandler(
    IDeviceCommandRepository devices,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IUserCommandRepository users,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ValidateDeviceCommand, RegisterDeviceResponse>
{
    public async Task<Result<RegisterDeviceResponse>> Handle(
        ValidateDeviceCommand request,
        CancellationToken cancellationToken)
    {
        if (request.AppClient == OrderPro.Modules.Identity.Domain.AppClient.Customer || request.AppClient == OrderPro.Modules.Identity.Domain.AppClient.Admin || request.AppClient == OrderPro.Modules.Identity.Domain.AppClient.Sales)
        {
            return new RegisterDeviceResponse(
                Guid.NewGuid(),
                Guid.NewGuid(),
                DevicePlatform.Android,
                true);
        }
        if (request.InstallationId != Guid.Empty
            && await devices.HasActiveInstallationForOtherUserAsync(
                request.InstallationId,
                request.AppClient,
                request.UserId,
                cancellationToken))
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.InstallationInUse);
        }

        Device? device = await devices.GetByUserAndInstallationIdAsync(
            request.UserId,
            request.InstallationId,
            request.AppClient,
            cancellationToken);
        if (device is null)
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.NotFound);
        }

        if (!device.IsActive)
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.NotValid);
        }

        DateTime now = clock.UtcNow;
        // 24h device-switch window is intentionally not enforced here yet.
        device.Touch(
            request.DeviceName,
            request.DeviceModel,
            request.OsVersion,
            request.AppVersion,
            now);

        User? user = await users.GetByIdAsync(request.UserId, cancellationToken);
        global::OrderPro.Modules.Identity.Domain.Sessions.Session? boundSession =
            await SessionDeviceBinder.TryBindAsync(
                sessions,
                request.UserId,
                device.Id,
                request.ExternalSessionId,
                now,
                cancellationToken,
                request.AppClient);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (boundSession is not null)
        {
            await SessionDeviceBinder.CacheBoundAsync(
                sessionCache,
                boundSession,
                user?.SecurityStamp ?? Guid.Empty,
                now,
                cancellationToken);
        }

        return new RegisterDeviceResponse(
            device.Id,
            device.InstallationId,
            device.Platform,
            device.IsActive);
    }
}
