using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.UnitTests.Devices;

public sealed class DeviceTests
{
    [Fact]
    public void Register_auto_approves_until_limit_is_reached()
    {
        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        string deviceId = Guid.NewGuid().ToString();

        Device first = Device.Register(userId, deviceId, "phone", "8.8.8.8", "ua", 0, 2, now).Value;
        Assert.True(first.IsApproved);

        Device waiting = Device.Register(userId, Guid.NewGuid().ToString(), "tablet", null, null, 2, 2, now).Value;
        Assert.False(waiting.IsApproved);
        Assert.Equal(now, waiting.ApprovalRequestedAt);
    }

    [Fact]
    public void Register_rejects_empty_identity()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(Device.Register(Guid.Empty, "device", null, null, null, 0, 2, now).IsFailure);
        Assert.True(Device.Register(Guid.NewGuid(), " ", null, null, null, 0, 2, now).IsFailure);
    }

    [Fact]
    public void Approve_requires_guid_device_id_and_respects_limit()
    {
        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);

        Device legacy = Device.Register(userId, "android-legacy", null, null, null, 0, 2, now).Value;
        Assert.True(legacy.Approve(0, 2, now).IsFailure);

        Device device = Device.Register(userId, Guid.NewGuid().ToString(), null, null, null, 2, 2, now).Value;
        Assert.True(device.Approve(2, 2, now).IsFailure);
        Assert.True(device.Approve(0, 2, now).IsSuccess);
        Assert.True(device.IsApproved);

        device.Revoke();
        Assert.False(device.IsActive);
        Assert.False(device.IsApproved);
    }

    [Fact]
    public void NormalizeLimit_never_drops_below_one()
    {
        Assert.Equal(1, DeviceTrustPolicy.NormalizeLimit(0));
        Assert.Equal(3, DeviceTrustPolicy.NormalizeLimit(3));
    }

    [Fact]
    public void NormalizeClientDeviceId_collapses_guid_forms()
    {
        var id = Guid.Parse("A1B2C3D4-E5F6-4789-A012-3456789ABCDE");
        string dashed = Device.NormalizeClientDeviceId(id.ToString("D"));
        Assert.Equal(dashed, Device.NormalizeClientDeviceId(id.ToString("N")));
        Assert.Equal(dashed, Device.NormalizeClientDeviceId(id.ToString("B")));
        Assert.Equal("android-legacy", Device.NormalizeClientDeviceId(" android-legacy "));
    }
}
