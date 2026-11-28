
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
namespace OrderPro.Modules.Identity.UnitTests.Devices;

public sealed class DeviceTests
{
    [Fact]
    public void Register_rejects_when_active_limit_reached()
    {
        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);

        Device first = Device.Register(userId, AppClient.Customer, DevicePlatform.Android, 0, 2, now).Value;
        Assert.True(first.IsActive);
        Assert.Equal(AppClient.Customer, first.AppClient);
        Assert.NotEqual(Guid.Empty, first.InstallationId);

        Assert.True(Device.Register(userId, AppClient.Customer, DevicePlatform.Ios, 2, 2, now).IsFailure);
    }

    [Fact]
    public void Register_rejects_empty_user()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(Device.Register(Guid.Empty, AppClient.Customer, DevicePlatform.Web, 0, 2, now).IsFailure);
    }

    [Fact]
    public void Activate_respects_limit_and_deactivate_clears_active()
    {
        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Device device = Device.Register(userId, AppClient.Sales, DevicePlatform.Android, 0, 2, now).Value;
        device.Deactivate(now);
        Assert.False(device.IsActive);
        Assert.Equal(now, device.DeactivatedAt);

        Assert.True(device.Activate(2, 2, now).IsFailure);
        Assert.True(device.Activate(0, 2, now).IsSuccess);
        Assert.True(device.IsActive);
        Assert.Null(device.DeactivatedAt);
    }

    [Fact]
    public void NormalizeLimit_never_drops_below_one()
    {
        Assert.Equal(1, DeviceTrustPolicy.NormalizeLimit(0));
        Assert.Equal(3, DeviceTrustPolicy.NormalizeLimit(3));
    }

    [Fact]
    public void Access_control_enforces_switch_window()
    {
        var userId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var control = DeviceAccessControl.Create(userId, now);

        Assert.True(control.TrySwitchAllowedDevice(first, 24, now).IsSuccess);
        Assert.Equal(first, control.AllowedDeviceId);
        Assert.Equal(now.AddHours(24), control.SwitchAllowedAt);

        Assert.True(control.TrySwitchAllowedDevice(second, 24, now.AddHours(1)).IsFailure);
        control.ForceAllowedDevice(second, 24, now.AddHours(1));
        Assert.Equal(second, control.AllowedDeviceId);
    }
}
