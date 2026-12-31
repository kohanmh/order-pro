using System.Security.Cryptography;
using System.Text;

namespace OrderPro.BuildingBlocks.Application.Security;

public static class InternalServiceKey
{
    public static bool Matches(string? provided, string? configured) =>
        !string.IsNullOrWhiteSpace(configured)
        && provided is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(configured));
}
