using OrderPro.BuildingBlocks.Domain;
using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Identity.Domain.Otps;

public sealed class OtpCode : AggregateRoot<Guid>
{
    private OtpCode() { }

    private OtpCode(Guid id) : base(id) { }

    public string Mobile { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public bool IsUsed { get; private set; }
    public OtpPurpose Purpose { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    public static OtpCode Issue(string mobile, string codeHash, DateTime createdAtUtc, DateTime expiresAtUtc,
        OtpPurpose purpose = OtpPurpose.Login) =>
        new(Guid.NewGuid())
        {
            Mobile = mobile,
            CodeHash = codeHash,
            IsUsed = false,
            Purpose = purpose,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };
}
