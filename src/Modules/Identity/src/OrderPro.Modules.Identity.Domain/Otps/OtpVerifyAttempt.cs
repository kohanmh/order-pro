using OrderPro.BuildingBlocks.Domain;
using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Identity.Domain.Otps;

public sealed class OtpVerifyAttempt : Entity<Guid>
{
    private OtpVerifyAttempt() { }

    private OtpVerifyAttempt(Guid id) : base(id) { }

    public Guid? OtpCodeId { get; private set; }
    public string IpAddress { get; private set; } = string.Empty;
    public bool HasChallenge { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static OtpVerifyAttempt Record(Guid? otpCodeId, string? ipAddress, bool hasChallenge, DateTime createdAtUtc) =>
        new(Guid.NewGuid())
        {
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
