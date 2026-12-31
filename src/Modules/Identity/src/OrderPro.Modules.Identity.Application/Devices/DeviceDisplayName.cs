namespace OrderPro.Modules.Identity.Application.Devices;

public static class DeviceDisplayName
{




    public static string ForList(string? deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return string.Empty;
        }

        string value = deviceName.Trim();
        if (!LooksLikeUserAgent(value))
        {
            return value;
        }

        string browser = Browser(value);
        string os = OperatingSystem(value);
        if (browser.Length == 0)
        {
            return os.Length == 0 ? Truncate(value) : os;
        }

        return os.Length == 0 ? browser : $"{browser} / {os}";
    }

    private static bool LooksLikeUserAgent(string value) =>
        value.StartsWith("Mozilla/", StringComparison.OrdinalIgnoreCase)
        || value.Contains("AppleWebKit/", StringComparison.OrdinalIgnoreCase)
        || value.Contains("Chrome/", StringComparison.OrdinalIgnoreCase);

    private static string Browser(string ua)
    {
        if (TryLabel(ua, "Edg/", "Edge", out string edge)
            || TryLabel(ua, "EdgA/", "Edge", out edge)
            || TryLabel(ua, "EdgiOS/", "Edge", out edge))
        {
            return edge;
        }

        if (TryLabel(ua, "OPR/", "Opera", out string opera)
            || TryLabel(ua, "Opera/", "Opera", out opera))
        {
            return opera;
        }

        if (TryLabel(ua, "Firefox/", "Firefox", out string firefox)
            || TryLabel(ua, "FxiOS/", "Firefox", out firefox))
        {
            return firefox;
        }

        if (TryLabel(ua, "CriOS/", "Chrome", out string chrome)
            || TryLabel(ua, "Chrome/", "Chrome", out chrome))
        {
            return chrome;
        }

        if (ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase)
            && TryLabel(ua, "Version/", "Safari", out string safari))
        {
            return safari;
        }

        return string.Empty;
    }

    private static string OperatingSystem(string ua)
    {
        if (ua.Contains("Windows NT", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows";
        }

        if (ua.Contains("Android", StringComparison.OrdinalIgnoreCase))
        {
            return "Android";
        }

        if (ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("iPad", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("iOS", StringComparison.OrdinalIgnoreCase))
        {
            return "iOS";
        }

        if (ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("Macintosh", StringComparison.OrdinalIgnoreCase))
        {
            return "macOS";
        }

        if (ua.Contains("CrOS", StringComparison.OrdinalIgnoreCase))
        {
            return "ChromeOS";
        }

        if (ua.Contains("Linux", StringComparison.OrdinalIgnoreCase))
        {
            return "Linux";
        }

        return string.Empty;
    }

    private static bool TryLabel(string ua, string token, string name, out string label)
    {
        string major = MajorVersion(ua, token);
        if (major.Length == 0)
        {
            label = string.Empty;
            return false;
        }

        label = $"{name} {major}";
        return true;
    }

    private static string MajorVersion(string ua, string token)
    {
        int index = ua.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return string.Empty;
        }

        int start = index + token.Length;
        int end = start;
        while (end < ua.Length && (char.IsAsciiDigit(ua[end]) || ua[end] == '.'))
        {
            end++;
        }

        if (end == start)
        {
            return string.Empty;
        }

        string version = ua[start..end];
        int dot = version.IndexOf('.');
        return dot < 0 ? version : version[..dot];
    }

    private static string Truncate(string value) =>
        value.Length <= 48 ? value : string.Concat(value.AsSpan(0, 45), "...");
}
