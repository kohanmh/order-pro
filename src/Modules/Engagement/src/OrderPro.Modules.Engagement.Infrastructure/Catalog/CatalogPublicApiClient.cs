using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Engagement.Infrastructure.Catalog;

internal sealed class CatalogPublicApiClient(ICatalogLookupApi catalog, IHttpContextAccessor context) : ICatalogClient
{
    private bool Authorized => context.HttpContext is { User.Identity.IsAuthenticated: true } request
            && request.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || !Authorized)
        {
            return [];
        }

        Result<IReadOnlyList<CatalogLookupProduct>> result = await catalog.LookupProductDetailsAsync(ids, cancellationToken);
        return result.IsFailure ? [] : [.. result.Value.Select(item => new ProductLookupDto(item.Id, item.Name, item.Sku, item.Barcode))];
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(
        IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CatalogCategoryLookupDto> categories = await GetCategoriesAsync(categoryIds, cancellationToken);
        return categories.Where(item => item.Id != Guid.Empty).GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    public async Task<IReadOnlyList<CatalogCategoryLookupDto>> GetCategoriesAsync(
        IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. categoryIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || !Authorized)
        {
            return [];
        }

        Result<IReadOnlyList<CatalogLookupCategory>> result = await catalog.LookupCategoriesAsync(ids, cancellationToken);
        return result.IsFailure ? [] : [.. result.Value.Where(item => item.Id != Guid.Empty)
            .Select(item => new CatalogCategoryLookupDto(item.Id, item.Name ?? string.Empty, MapParent(item.Parent)))];
    }

    private static CatalogCategoryParentDto? MapParent(CatalogLookupCategoryParent? parent) =>
        parent is null || parent.Id == Guid.Empty
            ? null : new CatalogCategoryParentDto(parent.Id, parent.Name ?? string.Empty, MapParent(parent.Parent));
}