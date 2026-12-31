using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
namespace OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;

public sealed class DevicePushToken : Entity<Guid>
{
    private DevicePushToken() { }

    private DevicePushToken(Guid id) : base(id) { }

    public Guid DeviceId { get; private set; }
    public PushProvider Provider { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public string TokenCiphertext { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime RegisteredAt { get; private set; }
    public DateTime? LastRefreshedAt { get; private set; }
    public DateTime? LastSuccessAt { get; private set; }
    public DateTime? InvalidatedAt { get; private set; }

    public static Result<DevicePushToken> Register(
        Guid deviceId,
        PushProvider provider,
        string tokenHash,
        string tokenCiphertext,
        DateTime now)
    {
        if (deviceId == Guid.Empty
            || !Enum.IsDefined(provider)
            || string.IsNullOrWhiteSpace(tokenHash)
            || string.IsNullOrWhiteSpace(tokenCiphertext))
        {
            return Result.Failure<DevicePushToken>(DeviceErrors.InvalidPushToken);
        }

        string hash = tokenHash.Trim();
        if (hash.Length > 128)
        {
            return Result.Failure<DevicePushToken>(DeviceErrors.InvalidPushToken);
        }

        return Result.Success(new DevicePushToken(Guid.NewGuid())
        {
            DeviceId = deviceId,
            Provider = provider,
            TokenHash = hash,
            TokenCiphertext = tokenCiphertext.Trim(),
            IsActive = true,
            RegisteredAt = now,
            LastRefreshedAt = now
        });
    }

    public Result Refresh(string tokenHash, string tokenCiphertext, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(tokenHash) || string.IsNullOrWhiteSpace(tokenCiphertext))
        {
            return Result.Failure(DeviceErrors.InvalidPushToken);
        }

        string hash = tokenHash.Trim();
        if (hash.Length > 128)
        {
            return Result.Failure(DeviceErrors.InvalidPushToken);
        }

        TokenHash = hash;
        TokenCiphertext = tokenCiphertext.Trim();
        IsActive = true;
        InvalidatedAt = null;
        LastRefreshedAt = now;
        return Result.Success();
    }

    public void MarkSuccess(DateTime now) => LastSuccessAt = now;

    public void Invalidate(DateTime now)
    {
        IsActive = false;
        InvalidatedAt = now;
    }
}
