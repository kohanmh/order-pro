using System.Security.Claims;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Identity;

public static class CatalogCallerIdentity
{
    public static bool TryGetId(ClaimsPrincipal claims, out Guid userId)
    {
        string? raw = claims.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? claims.FindFirst("sub")?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }
}
