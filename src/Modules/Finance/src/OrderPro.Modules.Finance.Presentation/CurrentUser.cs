using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.Finance.Presentation;

internal static class CurrentUser
{
    public static bool TryGetId(ClaimsPrincipal claims, out Guid userId)
    {
        string? raw = claims.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? claims.FindFirst("sub")?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }

    public static bool IsFinanceAdmin(ClaimsPrincipal claims) => claims.IsInRole("finance-admin");

    public static bool IsCustomerAdmin(ClaimsPrincipal claims) =>
        claims.IsInRole("customer-admin") || claims.IsInRole("finance-admin");
}

internal static class AccessToken
{
    public static string From(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return raw[prefix.Length..].Trim();
        }

        return raw.Trim();
    }
}
