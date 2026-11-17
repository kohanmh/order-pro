using OrderPro.Modules.Identity.Application.Devices;

namespace OrderPro.Modules.Identity.UnitTests.Devices;

public sealed class DeviceApplicationTests
{
    [Theory]
    [InlineData("android", "android")]
    [InlineData("Android", "android")]
    [InlineData("ios", "ios")]
    [InlineData("iOS", "ios")]
    [InlineData("web", "Web")]
    public void Resolve_maps_platform_os_device_names(string deviceName, string expected)
    {
        Assert.Equal(expected, DeviceApplication.Resolve(deviceName));
    }

    [Fact]
    public void Resolve_maps_user_agent_device_name_to_web()
    {
        const string ua =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/156.0.0.0 Safari/537.36";

        Assert.Equal(DeviceApplication.Web, DeviceApplication.Resolve(ua));
    }

    [Fact]
    public void Resolve_uses_user_agent_when_device_name_empty()
    {
        const string ua =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/156.0.0.0 Safari/537.36";

        Assert.Equal(DeviceApplication.Web, DeviceApplication.Resolve(null, ua));
    }
}
