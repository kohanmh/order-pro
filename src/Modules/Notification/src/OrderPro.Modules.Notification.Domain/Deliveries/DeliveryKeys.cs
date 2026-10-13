using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class DeliveryKeys
{
    public const int MaxLength = 160;
    public const int MaxBaseLength = 128;

    public static string ForRecipient(string baseKey, string destination)
    {
        string normalized = (baseKey ?? string.Empty).Trim();
        if (normalized.Length > MaxBaseLength)
        {
            normalized = normalized[..MaxBaseLength];
        }

        string stamp = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(destination)))[..16];
        string derived = $"{normalized}:{stamp}";
        return derived.Length <= MaxLength ? derived : stamp;
    }
}
