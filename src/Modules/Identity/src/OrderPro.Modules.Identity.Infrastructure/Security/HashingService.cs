using System.Security.Cryptography;
using System.Text;
using OrderPro.Modules.Identity.Application.Abstractions.Security;

namespace OrderPro.Modules.Identity.Infrastructure.Security;

internal sealed class HashingService : IHashingService
{
    public string Hash(string input)
    {
        byte[] byteValue = Encoding.UTF8.GetBytes(input);
        byte[] byteHash = SHA256.HashData(byteValue);
        return Convert.ToBase64String(byteHash);
    }

    public bool Verify(string input, string hash)
    {
        if (string.IsNullOrEmpty(hash))
        {
            return false;
        }

        string computed = Hash(input);
        byte[] left = Encoding.UTF8.GetBytes(computed);
        byte[] right = Encoding.UTF8.GetBytes(hash);
        return left.Length == right.Length
            && CryptographicOperations.FixedTimeEquals(left, right);
    }
}
