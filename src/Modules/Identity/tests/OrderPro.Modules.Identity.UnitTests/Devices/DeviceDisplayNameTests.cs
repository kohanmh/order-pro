using OrderPro.Modules.Identity.Application.Devices;

namespace OrderPro.Modules.Identity.UnitTests.Devices;

public sealed class DeviceDisplayNameTests
{
    [Fact]
    public void ForList_shortens_chrome_windows_user_agent()
    {
        const string ua =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/156.0.0.0 Safari/537.36";

        Assert.Equal("Chrome 156 / Windows", DeviceDisplayName.ForList(ua));
    }

    [Fact]
    public void ForList_keeps_mobile_device_names()
    {
        Assert.Equal("iPhone 14", DeviceDisplayName.ForList("iPhone 14"));
    }

    [Fact]
    public void ForList_prefers_edge_over_chrome_token()
    {
        const string ua =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36 Edg/120.0.0.0";

        Assert.Equal("Edge 120 / Windows", DeviceDisplayName.ForList(ua));
    }
}
