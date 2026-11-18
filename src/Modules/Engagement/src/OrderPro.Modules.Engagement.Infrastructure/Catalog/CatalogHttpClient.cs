using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Engagement.Infrastructure.Catalog;

internal sealed class CatalogHttpClient(HttpClient httpClient) : ICatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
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

            IReadOnlyList<ProductLookupDto>? products =
                await response.Content.ReadFromJsonAsync<IReadOnlyList<ProductLookupDto>>(Json, cancellationToken);

            return products ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CatalogCategoryLookupDto> categories =
            await GetCategoriesAsync(categoryIds, cancellationToken);

        return categories
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    public async Task<IReadOnlyList<CatalogCategoryLookupDto>> GetCategoriesAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. categoryIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/catalog/categories/by-ids",
                new { ids },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            CategoryLookupDto[] items =
                await response.Content.ReadFromJsonAsync<CategoryLookupDto[]>(Json, cancellationToken) ?? [];

            return items
                .Where(item => item.Id != Guid.Empty)
                .Select(MapCategory)
                .ToArray();
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static CatalogCategoryLookupDto MapCategory(CategoryLookupDto item) =>
        new(item.Id, item.Name ?? string.Empty, MapParent(item.Parent));

    private static CatalogCategoryParentDto? MapParent(CategoryParentDto? parent) =>
        parent is null || parent.Id == Guid.Empty
            ? null
            : new CatalogCategoryParentDto(
                parent.Id,
                parent.Name ?? string.Empty,
                MapParent(parent.Parent));

    private sealed record CategoryParentDto(Guid Id, string? Name, CategoryParentDto? Parent);

    private sealed record CategoryLookupDto(Guid Id, string? Name, CategoryParentDto? Parent);
}
