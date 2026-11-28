using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Devices;

internal static class DeviceAccessControlService
{
    public static async Task<DeviceAccessControl> GetOrCreateAsync(
        IDeviceAccessControlRepository repository,
        Guid userId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        DeviceAccessControl? existing = await repository.GetAsync(userId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = DeviceAccessControl.Create(userId, now);
        repository.Insert(created);
        return created;
    }

    public static async Task<Result> ApplyUserSwitchAsync(
        IDeviceAccessControlRepository repository,
        Guid userId,
        Guid deviceId,
        int intervalHours,
        DateTime now,
        CancellationToken cancellationToken,
        IDeviceRepository? devices = null,
        AppClient? appClient = null)
    {
        if (intervalHours <= 0)
        {
            return Result.Success();
        }

        DeviceAccessControl control = await GetOrCreateAsync(repository, userId, now, cancellationToken);

        // Device switch window is per AppClient — a Sales lock must not block Customer (and vice versa).
        if (devices is not null
            && appClient is AppClient currentApp
            && control.AllowedDeviceId is Guid allowedId
            && allowedId != deviceId)
        {
            Device? allowed = await devices.GetAsync(allowedId, cancellationToken);
            if (allowed is null || allowed.AppClient != currentApp)
            {
                control.ForceAllowedDevice(deviceId, intervalHours, now);
                return Result.Success();
            }
        }

        return control.TrySwitchAllowedDevice(deviceId, intervalHours, now);
    }

    public static async Task ForceSwitchAsync(
        IDeviceAccessControlRepository repository,
        Guid userId,
        Guid deviceId,
        int intervalHours,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (intervalHours <= 0)
        {
            return;
        }

        DeviceAccessControl control = await GetOrCreateAsync(repository, userId, now, cancellationToken);
        control.ForceAllowedDevice(deviceId, intervalHours, now);
    }

    public static async Task ClearIfAllowedAsync(
        IDeviceAccessControlRepository repository,
        Guid userId,
        Guid deviceId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        DeviceAccessControl? control = await repository.GetAsync(userId, cancellationToken);
        if (control is null || control.AllowedDeviceId != deviceId)
        {
            return;
        }

        control.ClearAllowedDevice(now);
    }
}
