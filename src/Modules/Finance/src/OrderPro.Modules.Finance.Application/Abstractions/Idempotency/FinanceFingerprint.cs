using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

internal static class FinanceFingerprint
{
    public static string Compute(object value)
    {
        string json = JsonSerializer.Serialize(value);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    public static string ComputeLower(object value)
    {
        string json = JsonSerializer.Serialize(value);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
}
