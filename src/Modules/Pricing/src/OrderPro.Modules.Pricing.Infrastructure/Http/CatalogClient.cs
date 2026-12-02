using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class CatalogClient(HttpClient httpClient) : ICatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        Guid? customerId = null,
        Guid? storeId = null,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            string path = "v1/catalog/products/by-ids";
            List<string> query = [];
            if (customerId is Guid cid && cid != Guid.Empty)
            {
                query.Add($"customerId={cid:D}");
            }

            if (storeId is Guid sid && sid != Guid.Empty)
            {
                query.Add($"storeId={sid:D}");
            }

            if (query.Count > 0)
            {
                path = $"{path}?{string.Join('&', query)}";
            }

            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                path,
                new { productIds = ids },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return await GetLookupFallbackAsync(ids, cancellationToken);
            }

            IReadOnlyList<CatalogProductCardDto>? cards =
                await response.Content.ReadFromJsonAsync<IReadOnlyList<CatalogProductCardDto>>(Json, cancellationToken);

            if (cards is null || cards.Count == 0)
            {
                return await GetLookupFallbackAsync(ids, cancellationToken);
            }

            List<ProductLookupDto> found =
            [
                .. cards
                    .Where(x => x.Id != Guid.Empty)
                    .Select(x => new ProductLookupDto(
                        x.Id,
                        x.Name ?? string.Empty,
                        x.Sku ?? string.Empty,
                        x.MinOrderQuantity <= 0 ? 1 : x.MinOrderQuantity,
                        x.MaxOrderQuantity,
                        x.PackSize <= 0 ? 1 : x.PackSize,
                        x.CatalogPrice > 0m ? x.CatalogPrice : x.BasePrice,
                        x.TaxPercent,
                        x.DiscountPercent,
                        x.MaxMarginPercent))
            ];

            // by-ids only returns active storefront cards; admin lists still need names for
            // inactive / filtered products. Fill gaps via lookup (same path single-id detail uses
            // when by-ids returns empty).
            HashSet<Guid> foundIds = [.. found.Select(x => x.Id)];
            Guid[] missing = [.. ids.Where(id => !foundIds.Contains(id))];
            if (missing.Length == 0)
            {
                return found;
            }

            IReadOnlyList<ProductLookupDto> fallback =
                await GetLookupFallbackAsync(missing, cancellationToken);
            if (fallback.Count == 0)
            {
                return found;
            }

            return [.. found, .. fallback];
        }
        catch (HttpRequestException)
        {
            return await GetLookupFallbackAsync(ids, cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return await GetLookupFallbackAsync(ids, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ProductLookupDto>> SearchProductsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchTerm) || httpClient.BaseAddress is null)
        {
            return [];
        }

        string q = Uri.EscapeDataString(searchTerm.Trim());
        using HttpResponseMessage response = await httpClient.GetAsync(
            $"v1/catalog/products/search?q={q}&limit=100",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        CatalogProductSearchPageDto? page =
            await response.Content.ReadFromJsonAsync<CatalogProductSearchPageDto>(Json, cancellationToken);

        if (page?.Items is null || page.Items.Count == 0)
        {
            return [];
        }

        return page.Items
            .Where(x => x.Id != Guid.Empty)
            .Select(x => new ProductLookupDto(x.Id, x.Name ?? string.Empty))
            .ToList();
    }

    public Task<IReadOnlyList<ProductLookupDto>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return Task.FromResult<IReadOnlyList<ProductLookupDto>>([]);
        }

        return GetLookupFallbackAsync(ids, cancellationToken);
    }

    private async Task<IReadOnlyList<ProductLookupDto>> GetLookupFallbackAsync(
        Guid[] ids,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
            "v1/catalog/products/lookup",
            new { ids },
            Json,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        IReadOnlyList<CatalogLookupDto>? products =
            await response.Content.ReadFromJsonAsync<IReadOnlyList<CatalogLookupDto>>(Json, cancellationToken);

        return products?
            .Where(x => x.Id != Guid.Empty)
            .Select(x => new ProductLookupDto(
                x.Id,
                x.Name ?? string.Empty,
                x.Sku ?? string.Empty,
                BasePrice: x.BasePrice,
                VendorId: x.VendorId,
                IsActive: x.IsActive))
            .ToList()
            ?? [];
    }

    private sealed record CatalogLookupDto(Guid Id, string? Name, string? Sku, decimal BasePrice, Guid? VendorId = null, bool IsActive = true);

    private sealed record CatalogProductCardDto(
        Guid Id,
        string? Name,
        string? Sku,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        decimal CatalogPrice,
        decimal BasePrice,
        decimal TaxPercent = 0m,
        decimal DiscountPercent = 0m,
        decimal MaxMarginPercent = 0m);

    private sealed record CatalogSearchItemDto(Guid Id, string? Name);

    private sealed record CatalogProductSearchPageDto(IReadOnlyList<CatalogSearchItemDto>? Items);
}
