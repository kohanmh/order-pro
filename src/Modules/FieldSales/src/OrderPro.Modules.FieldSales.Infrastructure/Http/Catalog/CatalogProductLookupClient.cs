using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using CatalogProductLookupItem = OrderPro.Modules.FieldSales.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.FieldSales.Infrastructure.Http.Catalog;

internal sealed class CatalogProductLookupClient(ICatalogLookupApi catalog, IHttpContextAccessor context) : ICatalogProductLookupClient
{
    public async Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> productIds, string accessToken, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || context.HttpContext is not { User.Identity.IsAuthenticated: true } request
            || !request.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(request.Request.Headers.Authorization.ToString()["Bearer ".Length..].Trim(), accessToken.Trim(), StringComparison.Ordinal))
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }

        Result<IReadOnlyList<CatalogLookupProduct>> result = await catalog.LookupProductDetailsAsync(ids, cancellationToken);
        return result.IsFailure ? new Dictionary<Guid, CatalogProductLookupItem>() : result.Value
            .Where(item => item.Id != Guid.Empty).GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => new CatalogProductLookupItem(group.Key, group.First().Name, group.First().Sku));
    }
}