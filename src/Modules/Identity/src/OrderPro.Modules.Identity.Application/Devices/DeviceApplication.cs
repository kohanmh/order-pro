using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices;

public static class DeviceApplication
{
    public static string ToApiName(DevicePlatform platform) =>
        platform switch
        {
            DevicePlatform.Android => "Android",
            DevicePlatform.Ios => "iOS",
            DevicePlatform.Web => "Web",
            _ => platform.ToString()
        };

    public static bool TryParsePlatform(string? value, out DevicePlatform platform)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Equals("android", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Android;
            return true;
        }

        if (text.Equals("ios", StringComparison.OrdinalIgnoreCase)
            || text.Equals("iphone", StringComparison.OrdinalIgnoreCase)
            || text.Equals("ipad", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Ios;
            return true;
        }

        if (text.Equals("web", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Web;
            return true;
        }

        return Enum.TryParse(text, ignoreCase: true, out platform) && Enum.IsDefined(platform);
    }
}
