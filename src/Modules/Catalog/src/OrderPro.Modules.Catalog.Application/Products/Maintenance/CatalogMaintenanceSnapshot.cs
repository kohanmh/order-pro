using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Catalog.Application.Products.Maintenance;

internal static class CatalogMaintenanceSnapshot
{
    public static string Compute(IEnumerable<Guid> identifiers)
    {
        string canonical = string.Join(',', identifiers.Select(x => x.ToString("N")));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    public static bool FixedEquals(string? supplied, string expected)
    {
        if (supplied is null)
        {
            return false;
        }

        byte[] left = Encoding.UTF8.GetBytes(supplied);
        byte[] right = Encoding.UTF8.GetBytes(expected);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}
