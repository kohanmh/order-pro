namespace OrderPro.Modules.Identity.Application.Devices;

public static class DeviceApplication
{
    public const string Web = "Web";
    public const string Android = "android";
    public const string Ios = "ios";

    public static string Resolve(string? deviceName, string? userAgent = null)
    {
        string name = (deviceName ?? string.Empty).Trim();
        if (name.Equals("android", StringComparison.OrdinalIgnoreCase))
        {
            return Android;
        }

        if (name.Equals("ios", StringComparison.OrdinalIgnoreCase))
        {
            return Ios;
        }

        if (name.Equals("web", StringComparison.OrdinalIgnoreCase)
            || LooksLikeUserAgent(name)
            || LooksLikeUserAgent(userAgent))
        {
            return Web;
        }

        return Web;
    }

    private static bool LooksLikeUserAgent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string text = value.Trim();
        return text.StartsWith("Mozilla/", StringComparison.OrdinalIgnoreCase)
            || text.Contains("AppleWebKit/", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Chrome/", StringComparison.OrdinalIgnoreCase);
    }
}
