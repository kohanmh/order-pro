using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal static class InternalKey
{
    public static bool Matches(HttpContext httpContext, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        byte[] provided = Encoding.UTF8.GetBytes(httpContext.Request.Headers["X-Internal-Key"].ToString());
        byte[] expected = Encoding.UTF8.GetBytes(configured);
        return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(provided, expected);
    }
}
