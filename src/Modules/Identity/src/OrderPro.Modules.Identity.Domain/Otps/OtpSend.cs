using OrderPro.BuildingBlocks.Domain;
using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Identity.Domain.Otps;

public sealed class OtpSend : Entity<Guid>
{
    private OtpSend() { }

    private OtpSend(Guid id) : base(id) { }

    public string Mobile { get; private set; } = string.Empty;
    public string IpAddress { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static OtpSend Record(string mobile, string? ipAddress, DateTime createdAtUtc) =>
        new(Guid.NewGuid())
        {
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
