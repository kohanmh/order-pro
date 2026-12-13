using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Identity.Domain.Otps;

public static class OtpCodeHasher
{
    public static string Hash(string pepper, string code)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper), Encoding.UTF8.GetBytes(code));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed class OtpCode
{
    private OtpCode()
    {
    }

    public Guid Id { get; private set; }
    public string Mobile { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public bool IsUsed { get; private set; }
    public OtpPurpose Purpose { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    public static OtpCode Issue(string mobile, string codeHash, DateTime createdAtUtc, DateTime expiresAtUtc,
        OtpPurpose purpose = OtpPurpose.Login) =>
        new()
        {
            Id = Guid.NewGuid(),
            Mobile = mobile,
            CodeHash = codeHash,
            IsUsed = false,
            Purpose = purpose,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };
}

public sealed class OtpSend
{
    private OtpSend()
    {
    }

    public Guid Id { get; private set; }
    public string Mobile { get; private set; } = string.Empty;
    public string IpAddress { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static OtpSend Record(string mobile, string? ipAddress, DateTime createdAtUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            Mobile = mobile,
            IpAddress = Trim(ipAddress),
            CreatedAtUtc = createdAtUtc
        };

    private static string Trim(string? ipAddress)
    {
        string text = (ipAddress ?? string.Empty).Trim();
        return text.Length <= 45 ? text : text[..45];
    }
}

public sealed class OtpVerifyAttempt
{
    private OtpVerifyAttempt()
    {
    }

    public Guid Id { get; private set; }
    public Guid? OtpCodeId { get; private set; }
    public string IpAddress { get; private set; } = string.Empty;
    public bool HasChallenge { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static OtpVerifyAttempt Record(Guid? otpCodeId, string? ipAddress, bool hasChallenge, DateTime createdAtUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            OtpCodeId = otpCodeId,
            IpAddress = Trim(ipAddress),
            HasChallenge = hasChallenge,
            CreatedAtUtc = createdAtUtc
        };

    private static string Trim(string? ipAddress)
    {
        string text = (ipAddress ?? string.Empty).Trim();
        return text.Length <= 45 ? text : text[..45];
    }
}
