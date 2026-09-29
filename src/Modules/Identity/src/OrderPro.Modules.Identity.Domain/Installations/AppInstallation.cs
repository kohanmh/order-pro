namespace OrderPro.Modules.Identity.Domain.Installations;

public sealed class AppInstallation
{
    private AppInstallation()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string DeviceId { get; private set; } = string.Empty;
    public string Platform { get; private set; } = string.Empty;
    public string UserAgent { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime InstalledAtUtc { get; private set; }
    public DateTime LastSeenUtc { get; private set; }

    public static AppInstallation Create(Guid userId, string deviceId, string? platform, string? userAgent, DateTime nowUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DeviceId = deviceId.Trim(),
            Platform = NormalizePlatform(platform),
            UserAgent = userAgent ?? string.Empty,
            IsActive = true,
            InstalledAtUtc = nowUtc,
            LastSeenUtc = nowUtc
        };

    public void Touch(string? platform, string? userAgent, DateTime nowUtc)
    {
        IsActive = true;
        if (!string.IsNullOrWhiteSpace(platform))
        {
            Platform = NormalizePlatform(platform);
        }

        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            UserAgent = userAgent;
        }

        LastSeenUtc = nowUtc;
    }

    private static string NormalizePlatform(string? platform)
    {
        string text = (platform ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return "PWA";
        }

        return text.Length <= 50 ? text : text[..50];
    }
}
