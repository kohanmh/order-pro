using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.Devices;

public sealed class Device : AggregateRoot<Guid>
{
    private Device() { }

    private Device(Guid id) : base(id) { }

    public Guid UserId { get; private set; }
    public Guid InstallationId { get; private set; }
    public AppClient AppClient { get; private set; }
    public DevicePlatform Platform { get; private set; }
    public string? DeviceName { get; private set; }
    public string? DeviceModel { get; private set; }
    public string? OsVersion { get; private set; }
    public string? AppVersion { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime RegisteredAt { get; private set; }
    public DateTime? LastSeenAt { get; private set; }
    public DateTime? DeactivatedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Result<Device> Register(
        Guid userId,
        AppClient appClient,
        DevicePlatform platform,
        int otherActiveCount,
        int maxActiveDevices,
        DateTime now,
        Guid? installationId = null,
        string? deviceName = null,
        string? deviceModel = null,
        string? osVersion = null,
        string? appVersion = null)
    {
        if (userId == Guid.Empty || !Enum.IsDefined(appClient) || !Enum.IsDefined(platform))
        {
            return Result.Failure<Device>(DeviceErrors.InvalidIdentity);
        }

        if (otherActiveCount >= DeviceTrustPolicy.NormalizeLimit(maxActiveDevices))
        {
            return Result.Failure<Device>(DeviceErrors.LimitReached);
        }

        Guid installId = installationId is Guid value && value != Guid.Empty
            ? value
            : Guid.NewGuid();

        return Result.Success(new Device(Guid.NewGuid())
        {
            UserId = userId,
            InstallationId = installId,
            AppClient = appClient,
            Platform = platform,
            DeviceName = TrimTo(deviceName, 150),
            DeviceModel = TrimTo(deviceModel, 150),
            OsVersion = TrimTo(osVersion, 50),
            AppVersion = TrimTo(appVersion, 50),
            IsActive = true,
            RegisteredAt = now,
            LastSeenAt = now,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public void Touch(
        string? deviceName,
        string? deviceModel,
        string? osVersion,
        string? appVersion,
        DateTime now)
    {
        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            DeviceName = TrimTo(deviceName, 150);
        }

        if (!string.IsNullOrWhiteSpace(deviceModel))
        {
            DeviceModel = TrimTo(deviceModel, 150);
        }

        if (!string.IsNullOrWhiteSpace(osVersion))
        {
            OsVersion = TrimTo(osVersion, 50);
        }

        if (!string.IsNullOrWhiteSpace(appVersion))
        {
            AppVersion = TrimTo(appVersion, 50);
        }

        LastSeenAt = now;
        UpdatedAt = now;
    }

    public Result Activate(int otherActiveCount, int maxActiveDevices, DateTime now)
    {
        if (IsActive)
        {
            LastSeenAt = now;
            UpdatedAt = now;
            return Result.Success();
        }

        if (otherActiveCount >= DeviceTrustPolicy.NormalizeLimit(maxActiveDevices))
        {
            return Result.Failure(DeviceErrors.LimitReached);
        }

        IsActive = true;
        DeactivatedAt = null;
        LastSeenAt = now;
        UpdatedAt = now;
        return Result.Success();
    }

    public void Deactivate(DateTime now)
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        DeactivatedAt = now;
        UpdatedAt = now;
    }

    private static string? TrimTo(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= max ? text : text[..max];
    }
}
