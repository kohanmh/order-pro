namespace OrderPro.Modules.Identity.Application.Devices;

public static class DeviceDisplayName
{
    public const string DeviceListSearchSql =
        """
        LOWER(ISNULL(d.DeviceName, N'')) LIKE N'%' + LOWER(@Search) + N'%'
        OR LOWER(CASE
            WHEN d.DeviceName LIKE N'Mozilla/%'
              OR d.DeviceName LIKE N'%AppleWebKit/%'
              OR d.DeviceName LIKE N'%Chrome/%'
            THEN LTRIM(RTRIM(CONCAT(
                CASE
                    WHEN d.DeviceName LIKE N'%Edg/%' OR d.DeviceName LIKE N'%EdgA/%' OR d.DeviceName LIKE N'%EdgiOS/%' THEN N'Edge'
                    WHEN d.DeviceName LIKE N'%OPR/%' OR d.DeviceName LIKE N'%Opera/%' THEN N'Opera'
                    WHEN d.DeviceName LIKE N'%Firefox/%' OR d.DeviceName LIKE N'%FxiOS/%' THEN N'Firefox'
                    WHEN d.DeviceName LIKE N'%CriOS/%' OR d.DeviceName LIKE N'%Chrome/%' THEN N'Chrome'
                    WHEN d.DeviceName LIKE N'%Safari/%' AND d.DeviceName LIKE N'%Version/%' THEN N'Safari'
                    ELSE N''
                END,
                CASE
                    WHEN (
                        d.DeviceName LIKE N'%Windows NT%'
                        OR d.DeviceName LIKE N'%Android%'
                        OR d.DeviceName LIKE N'%iPhone%'
                        OR d.DeviceName LIKE N'%iPad%'
                        OR d.DeviceName LIKE N'%iOS%'
                        OR d.DeviceName LIKE N'%Mac OS X%'
                        OR d.DeviceName LIKE N'%Macintosh%'
                        OR d.DeviceName LIKE N'%CrOS%'
                        OR d.DeviceName LIKE N'%Linux%'
                    ) AND (
                        d.DeviceName LIKE N'%Edg/%' OR d.DeviceName LIKE N'%EdgA/%' OR d.DeviceName LIKE N'%EdgiOS/%'
                        OR d.DeviceName LIKE N'%OPR/%' OR d.DeviceName LIKE N'%Opera/%'
                        OR d.DeviceName LIKE N'%Firefox/%' OR d.DeviceName LIKE N'%FxiOS/%'
                        OR d.DeviceName LIKE N'%CriOS/%' OR d.DeviceName LIKE N'%Chrome/%'
                        OR (d.DeviceName LIKE N'%Safari/%' AND d.DeviceName LIKE N'%Version/%')
                    ) THEN N' / '
                    ELSE N''
                END,
                CASE
                    WHEN d.DeviceName LIKE N'%Windows NT%' THEN N'Windows'
                    WHEN d.DeviceName LIKE N'%Android%' THEN N'Android'
                    WHEN d.DeviceName LIKE N'%iPhone%' OR d.DeviceName LIKE N'%iPad%' OR d.DeviceName LIKE N'%iOS%' THEN N'iOS'
                    WHEN d.DeviceName LIKE N'%Mac OS X%' OR d.DeviceName LIKE N'%Macintosh%' THEN N'macOS'
                    WHEN d.DeviceName LIKE N'%CrOS%' THEN N'ChromeOS'
                    WHEN d.DeviceName LIKE N'%Linux%' THEN N'Linux'
                    ELSE N''
                END
            )))
            ELSE ISNULL(d.DeviceName, N'')
        END) LIKE N'%' + LOWER(@Search) + N'%'
        """;

    public const string SessionListSearchSql =
        """
        LOWER(ISNULL(ISNULL(d.[DeviceName], s.[UserAgent]), N'')) LIKE N'%' + LOWER(@Search) + N'%'
        OR LOWER(CASE
            WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'Mozilla/%'
              OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%AppleWebKit/%'
              OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Chrome/%'
            THEN LTRIM(RTRIM(CONCAT(
                CASE
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Edg/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%EdgA/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%EdgiOS/%' THEN N'Edge'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%OPR/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Opera/%' THEN N'Opera'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Firefox/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%FxiOS/%' THEN N'Firefox'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%CriOS/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Chrome/%' THEN N'Chrome'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Safari/%' AND ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Version/%' THEN N'Safari'
                    ELSE N''
                END,
                CASE
                    WHEN (
                        ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Windows NT%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Android%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iPhone%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iPad%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iOS%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Mac OS X%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Macintosh%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%CrOS%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Linux%'
                    ) AND (
                        ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Edg/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%EdgA/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%EdgiOS/%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%OPR/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Opera/%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Firefox/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%FxiOS/%'
                        OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%CriOS/%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Chrome/%'
                        OR (ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Safari/%' AND ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Version/%')
                    ) THEN N' / '
                    ELSE N''
                END,
                CASE
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Windows NT%' THEN N'Windows'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Android%' THEN N'Android'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iPhone%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iPad%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%iOS%' THEN N'iOS'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Mac OS X%' OR ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Macintosh%' THEN N'macOS'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%CrOS%' THEN N'ChromeOS'
                    WHEN ISNULL(d.[DeviceName], s.[UserAgent]) LIKE N'%Linux%' THEN N'Linux'
                    ELSE N''
                END
            )))
            ELSE ISNULL(ISNULL(d.[DeviceName], s.[UserAgent]), N'')
        END) LIKE N'%' + LOWER(@Search) + N'%'
        """;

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
