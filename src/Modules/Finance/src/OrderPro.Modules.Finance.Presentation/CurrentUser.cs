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

    /// <summary>True when the principal has any finance admin write/review policy.</summary>
    public static bool IsFinanceAdmin(ClaimsPrincipal claims) =>
        claims.HasClaim("permission", Permissions.Write)
        || claims.HasClaim("permission", Permissions.PaymentsWrite)
        || claims.HasClaim("permission", Permissions.ReversalsWrite)
        || claims.HasClaim("permission", Permissions.CreditsWrite)
        || claims.HasClaim("permission", Permissions.WalletsWrite)
        || claims.HasClaim("permission", Permissions.TopUpsReview)
        || claims.HasClaim("permission", Permissions.CreditNotesWrite)
        || claims.HasClaim("permission", Permissions.ReconciliationWrite)
        || claims.IsInRole("Super User");

    /// <summary>True when the principal can read finance documents.</summary>
    public static bool CanReadFinance(ClaimsPrincipal claims) =>
        claims.HasClaim("permission", Permissions.Read)
        || IsFinanceAdmin(claims);

    public static bool IsCustomerAdmin(ClaimsPrincipal claims) =>
        claims.HasClaim("permission", "customers-manage")
        || claims.HasClaim("permission", "customers-access")
        || claims.IsInRole("Super User");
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