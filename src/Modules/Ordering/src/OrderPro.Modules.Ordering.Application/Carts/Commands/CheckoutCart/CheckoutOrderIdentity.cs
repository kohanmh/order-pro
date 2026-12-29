using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

/// <summary>
/// Checkout retries keep the same idempotency key, so the in-memory order id
/// must stay stable until the order row is claimed.
/// </summary>
internal static class CheckoutOrderIdentity
{
    internal static Guid FromCheckoutKey(Guid actorUserId, Guid cartId, string idempotencyKey)
    {
        string material = "checkout_cart:"
            + actorUserId.ToString("N")
            + ":"
            + cartId.ToString("N")
            + ":"
            + idempotencyKey.Trim();
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        Span<byte> bytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(bytes);
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}
