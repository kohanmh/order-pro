using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Devices;

public sealed class Device
{
    private Device()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string DeviceId { get; private set; } = string.Empty;
    public string DeviceName { get; private set; } = string.Empty;
    public string? IpAddress { get; private set; }
    public string UserAgent { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public bool IsApproved { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateTime? ApprovalRequestedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime LastSeen { get; private set; }

    public static Result<Device> Register(
        Guid userId,
        string deviceId,
        string? deviceName,
        string? ipAddress,
        string? userAgent,
        int otherApprovedActiveCount,
        int maxActiveDevices,
        DateTime now)
    {
        string normalizedDeviceId = NormalizeClientDeviceId(deviceId);
        if (userId == Guid.Empty || normalizedDeviceId.Length is 0 or > 255)
        {
            return Result.Failure<Device>(DeviceErrors.InvalidIdentity);
        }

        bool approved = otherApprovedActiveCount < DeviceTrustPolicy.NormalizeLimit(maxActiveDevices);
        return Result.Success(new Device
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DeviceId = normalizedDeviceId,
            DeviceName = TrimTo(deviceName, 255),
            IpAddress = NormalizeIp(ipAddress),
            UserAgent = userAgent ?? string.Empty,
            IsActive = true,
            IsApproved = approved,
            ApprovedAt = approved ? now : null,
            ApprovalRequestedAt = approved ? null : now,
            CreatedAt = now,
            LastSeen = now
        });
    }

    public void Touch(string? deviceName, string? ipAddress, string? userAgent, DateTime now)
    {
        if (!IsActive)
        {
            IsActive = true;
            IsApproved = false;
            ApprovedAt = null;
            ApprovalRequestedAt = now;
        }

        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            DeviceName = TrimTo(deviceName, 255);
        }

        string? ip = NormalizeIp(ipAddress);
        if (ip is not null)
        {
            IpAddress = ip;
        }

        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            UserAgent = userAgent;
        }

        LastSeen = now;
    }

    public Result Approve(int otherApprovedActiveCount, int maxActiveDevices, DateTime now)
    {
        if (!Guid.TryParse(DeviceId, out Guid parsed) || parsed == Guid.Empty)
        {
            return Result.Failure(DeviceErrors.LegacyDeviceId);
        }

        if (IsActive && IsApproved)
        {
            return Result.Success();
        }

        if (otherApprovedActiveCount >= DeviceTrustPolicy.NormalizeLimit(maxActiveDevices))
        {
            return Result.Failure(DeviceErrors.LimitReached);
        }

        IsActive = true;
        IsApproved = true;
        ApprovedAt = now;
        ApprovalRequestedAt = null;
        return Result.Success();
    }

    public void Revoke()
    {
        IsActive = false;
        IsApproved = false;
        ApprovedAt = null;
        ApprovalRequestedAt = null;
    }

    /// <summary>
    /// Client installation key: Guid forms collapse to lowercase "D" so OTP
    /// verify reuses the same Devices row across logins.
    /// </summary>
    public static string NormalizeClientDeviceId(string? deviceId)
    {
        string text = (deviceId ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return string.Empty;
        }

        return Guid.TryParse(text, out Guid parsed) && parsed != Guid.Empty
            ? parsed.ToString("D")
            : text;
    }

    private static string TrimTo(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }

    private static string? NormalizeIp(string? value)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= 45 ? text : text[..45];
    }
}
