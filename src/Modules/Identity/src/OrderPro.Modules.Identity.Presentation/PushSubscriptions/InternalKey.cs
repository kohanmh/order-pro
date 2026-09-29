using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal static class InternalKey
{
    public static bool Matches(HttpContext httpContext, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        string provided = httpContext.Request.Headers["X-Internal-Key"].ToString();
        byte[] left = Encoding.UTF8.GetBytes(provided);
        byte[] right = Encoding.UTF8.GetBytes(configured);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}
