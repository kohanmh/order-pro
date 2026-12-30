using System.Security.Claims;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Presentation;

internal static class CurrentUser
{
    public static bool TryGetId(ClaimsPrincipal claims, out Guid userId) =>
        CatalogCallerIdentity.TryGetId(claims, out userId);
}
