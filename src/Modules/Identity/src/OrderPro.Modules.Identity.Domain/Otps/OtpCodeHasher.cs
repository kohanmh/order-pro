using OrderPro.BuildingBlocks.Domain;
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
