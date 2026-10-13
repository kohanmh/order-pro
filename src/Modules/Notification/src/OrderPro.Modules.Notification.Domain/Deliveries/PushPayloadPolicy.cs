using System.Text;
using System.Text.RegularExpressions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class PushPayloadPolicy
{
    public const int MaxUtf8Bytes = 3800;
    private static readonly Regex Base64Url = new(
        "^[A-Za-z0-9_-]+$",
        RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    public static Result ValidateLocalPath(string? value, bool asset)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return asset ? Result.Success() : Result.Failure(NotificationErrors.InvalidPayload);
        }

        string path = value.Trim();
        if (path != value
            || path.Length > 500
            || !path.StartsWith('/')
            || path.StartsWith("//", StringComparison.Ordinal)
            || path.Contains('\\', StringComparison.Ordinal)
            || path.Contains("://", StringComparison.Ordinal)
            || path.Any(character => character < 32))
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        if (asset && !path.StartsWith("/static/", StringComparison.Ordinal)
            && !path.StartsWith("/media/", StringComparison.Ordinal))
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        return Result.Success();
    }

    public static Result ValidateSubscriptionKeys(string p256dh, string auth)
    {
        if (!TryDecode(p256dh, 65, out byte[] point) || point[0] != 0x04)
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        return TryDecode(auth, 16, out _)
            ? Result.Success()
            : Result.Failure(NotificationErrors.InvalidPayload);
    }

    public static Result ValidateUtf8Size(string payloadJson) =>
        Encoding.UTF8.GetByteCount(payloadJson) <= MaxUtf8Bytes
            ? Result.Success()
            : Result.Failure(NotificationErrors.InvalidPayload);

    private static bool TryDecode(string value, int expectedLength, out byte[] decoded)
    {
        decoded = [];
        if (string.IsNullOrWhiteSpace(value) || !Base64Url.IsMatch(value))
        {
            return false;
        }

        string padded = value.PadRight(value.Length + (4 - value.Length % 4) % 4, '=');
        try
        {
            decoded = Convert.FromBase64String(padded.Replace('-', '+').Replace('_', '/'));
        }
        catch (FormatException)
        {
            return false;
        }

        return decoded.Length == expectedLength;
    }
}
