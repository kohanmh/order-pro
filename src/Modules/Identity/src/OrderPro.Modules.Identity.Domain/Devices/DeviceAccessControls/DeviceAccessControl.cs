using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;

public sealed class DeviceAccessControl : AggregateRoot<Guid>
{
    private DeviceAccessControl()
    {
    }

    private DeviceAccessControl(Guid id) : base(id) { }

    public Guid UserId => Id;
    public Guid? AllowedDeviceId { get; private set; }
    public DateTime? AccessStartedAt { get; private set; }
    public DateTime? SwitchAllowedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static DeviceAccessControl Create(Guid userId, DateTime now) =>
        CreateWithIdentity(userId, now);

    private static DeviceAccessControl CreateWithIdentity(Guid userId, DateTime now)
    {
        DeviceAccessControl control = userId == Guid.Empty ? new() : new(userId);
        control.UpdatedAt = now;
        return control;
    }

    public Result TrySwitchAllowedDevice(Guid deviceId, int intervalHours, DateTime now)
    {
        if (deviceId == Guid.Empty)
        {
            return Result.Failure(DeviceErrors.InvalidIdentity);
        }

        if (AllowedDeviceId == deviceId)
        {
            return Result.Success();
        }

        if (intervalHours > 0
            && AllowedDeviceId is not null
            && SwitchAllowedAt is DateTime until
            && now < until)
        {
            return Result.Failure(DeviceErrors.SwitchNotAllowedYet);
        }

        ApplyAllowedDevice(deviceId, intervalHours, now);
        return Result.Success();
    }

    public void ForceAllowedDevice(Guid deviceId, int intervalHours, DateTime now)
    {
        if (deviceId == Guid.Empty)
        {
            return;
        }

        ApplyAllowedDevice(deviceId, intervalHours, now);
    }

    public void ClearAllowedDevice(DateTime now)
    {
        AllowedDeviceId = null;
        AccessStartedAt = null;
        SwitchAllowedAt = null;
        UpdatedAt = now;
    }

    private void ApplyAllowedDevice(Guid deviceId, int intervalHours, DateTime now)
    {
        AllowedDeviceId = deviceId;
        AccessStartedAt = now;
        SwitchAllowedAt = intervalHours > 0 ? now.AddHours(intervalHours) : null;
        UpdatedAt = now;
    }
}
