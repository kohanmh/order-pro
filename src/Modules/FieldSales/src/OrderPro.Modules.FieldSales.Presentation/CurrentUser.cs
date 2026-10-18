using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.FieldSales.Presentation;

internal static class CurrentUser
{
    private const string PermissionClaimType = "permission";

    public static bool TryGetId(ClaimsPrincipal claims, out Guid userId)
    {
        string? raw = claims.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? claims.FindFirst("sub")?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }

    public static bool HasPermission(ClaimsPrincipal claims, string permission) =>
        claims.FindAll(PermissionClaimType).Any(claim => claim.Value == permission);

    public static string AccessToken(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
