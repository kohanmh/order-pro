using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Application.Devices;

namespace OrderPro.Modules.Identity.UnitTests.Devices;

public sealed class DeviceApplicationTests
{
    [Theory]
    [InlineData("android", DevicePlatform.Android)]
    [InlineData("Android", DevicePlatform.Android)]
    [InlineData("ios", DevicePlatform.Ios)]
    [InlineData("iOS", DevicePlatform.Ios)]
    [InlineData("web", DevicePlatform.Web)]
    public void TryParsePlatform_maps_common_names(string value, DevicePlatform expected)
    {
        Assert.True(DeviceApplication.TryParsePlatform(value, out DevicePlatform platform));
        Assert.Equal(expected, platform);
    }

    [Fact]
    public void ToApiName_maps_ios_display()
    {
        Assert.Equal("iOS", DeviceApplication.ToApiName(DevicePlatform.Ios));
        Assert.Equal("Android", DeviceApplication.ToApiName(DevicePlatform.Android));
        Assert.Equal("Web", DeviceApplication.ToApiName(DevicePlatform.Web));
    }
}
