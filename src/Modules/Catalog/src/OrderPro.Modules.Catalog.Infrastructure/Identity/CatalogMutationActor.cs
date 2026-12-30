using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Identity;

internal sealed class CatalogMutationActor(IHttpContextAccessor httpContext) : ICatalogMutationActor
{
    public string? GetActor()
    {
        if (httpContext.HttpContext is not { } context)
        {
            return "catalog-in-process";
        }

        ClaimsIdentity[] authenticated = context.User.Identities.Where(identity => identity.IsAuthenticated).ToArray();
        string[] identifiers = authenticated.SelectMany(identity => identity.Claims)
            .Where(claim => claim.Type is ClaimTypes.NameIdentifier or "sub")
            .Select(claim => Guid.TryParse(claim.Value, out Guid id) && id != Guid.Empty ? id.ToString("D") : string.Empty)
            .Distinct(StringComparer.Ordinal).ToArray();

        return identifiers is [var actor] && actor.Length > 0 ? actor : null;
    }
}
