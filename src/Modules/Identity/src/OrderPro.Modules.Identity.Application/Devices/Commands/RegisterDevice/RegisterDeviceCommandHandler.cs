using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;

internal sealed class RegisterDeviceCommandHandler(
    IDeviceCommandRepository devices,
    IDeviceAccessControlCommandRepository accessControls,
    IDevicePushTokenCommandRepository pushTokens,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IUserCommandRepository users,
    IEncryptionService encryption,
    IHashingService hashing,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RegisterDeviceCommand, RegisterDeviceResponse>
{
    public async Task<Result<RegisterDeviceResponse>> Handle(
        RegisterDeviceCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.AppClient))
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.InvalidIdentity);
        }

        if (!DeviceApplication.TryParsePlatform(request.Platform, out DevicePlatform platform))
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.InvalidIdentity);
        }

        User? user = await users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<RegisterDeviceResponse>(DeviceErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        int maxActive = DevicePolicy.MaxActive(user);
        int intervalHours = DevicePolicy.AccessIntervalHours(user);
        Device device;

        if (request.InstallationId is Guid installationId && installationId != Guid.Empty)
        {
            if (await devices.HasActiveInstallationForOtherUserAsync(
                    installationId,
                    request.AppClient,
                    request.UserId,
                    cancellationToken))
            {
                return Result.Failure<RegisterDeviceResponse>(DeviceErrors.InstallationInUse);
            }

            Device? existing = await devices.GetByUserAndInstallationIdAsync(
                request.UserId,
                installationId,
                request.AppClient,
                cancellationToken);
            if (existing is not null)
            {
                if (!existing.IsActive)
                {
                    int others = await devices.CountActiveAsync(
                        request.UserId,
                        request.AppClient,
                        existing.Id,
                        cancellationToken);
                    Result activated = existing.Activate(others, maxActive, now);
                    if (activated.IsFailure)
                    {
                        return Result.Failure<RegisterDeviceResponse>(activated.Error);
                    }
                }

                existing.Touch(
                    request.DeviceName,
                    request.DeviceModel,
                    request.OsVersion,
                    request.AppVersion,
                    now);
                device = existing;
            }
            else
            {
                int active = await devices.CountActiveAsync(
                    request.UserId,
                    request.AppClient,
                    null,
                    cancellationToken);
                Result<Device> created = Device.Register(
                    request.UserId,
                    request.AppClient,
                    platform,
                    active,
                    maxActive,
                    now,
                    installationId,
                    request.DeviceName,
                    request.DeviceModel,
                    request.OsVersion,
                    request.AppVersion);
                if (created.IsFailure)
                {
                    return Result.Failure<RegisterDeviceResponse>(created.Error);
                }

                device = created.Value;
                devices.Add(device);
            }
        }
        else
        {
            int active = await devices.CountActiveAsync(
                request.UserId,
                request.AppClient,
                null,
                cancellationToken);
            Result<Device> created = Device.Register(
                request.UserId,
                request.AppClient,
                platform,
                active,
                maxActive,
                now,
                null,
                request.DeviceName,
                request.DeviceModel,
                request.OsVersion,
                request.AppVersion);
            if (created.IsFailure)
            {
                return Result.Failure<RegisterDeviceResponse>(created.Error);
            }

            device = created.Value;
            devices.Add(device);
        }

        Result switchResult = await DeviceAccessControlService.ApplyUserSwitchAsync(
            accessControls,
            request.UserId,
            device.Id,
            intervalHours,
            now,
            cancellationToken,
            devices,
            request.AppClient);
        if (switchResult.IsFailure)
        {
            return Result.Failure<RegisterDeviceResponse>(switchResult.Error);
        }

        Result pushResult = await UpsertPushTokenAsync(device.Id, request, now, cancellationToken);
        if (pushResult.IsFailure)
        {
            return Result.Failure<RegisterDeviceResponse>(pushResult.Error);
        }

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
                user.SecurityStamp,
                now,
                cancellationToken);
        }

        return new RegisterDeviceResponse(device.Id, device.InstallationId, device.Platform, device.IsActive);
    }

    private async Task<Result> UpsertPushTokenAsync(
        Guid deviceId,
        RegisterDeviceCommand request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PushToken))
        {
            return Result.Success();
        }

        string plain = request.PushToken.Trim();
        string hash = hashing.Hash(plain);
        string cipher = encryption.Encrypt(plain);
        DevicePushToken? existing = await pushTokens.GetByDeviceAndProviderAsync(
            deviceId,
            request.PushProvider,
            cancellationToken);
        if (existing is null)
        {
            Result<DevicePushToken> created = DevicePushToken.Register(
                deviceId,
                request.PushProvider,
                hash,
                cipher,
                now);
            if (created.IsFailure)
            {
                return created;
            }

            pushTokens.Add(created.Value);
            return Result.Success();
        }

        return existing.Refresh(hash, cipher, now);
    }
}
