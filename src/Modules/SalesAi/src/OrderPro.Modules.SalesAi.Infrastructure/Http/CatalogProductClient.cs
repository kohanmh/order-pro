using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class CatalogProductClient(HttpClient httpClient) : ICatalogProductClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlySet<Guid>> lookup = await LookupExistingProductIdsAsync(productIds, cancellationToken);
        return lookup.IsSuccess ? lookup.Value : new HashSet<Guid>();
    }

    public async Task<Result<IReadOnlySet<Guid>>> LookupExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlySet<Guid>>(new HashSet<Guid>());
        }

        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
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
                return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
            }

            ProductLookupDto[]? items =
                await response.Content.ReadFromJsonAsync<ProductLookupDto[]>(Json, cancellationToken);
            if (items is null)
            {
                return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
            }

            HashSet<Guid> found = [.. items.Where(item => item.Id != Guid.Empty).Select(item => item.Id)];
            return Result.Success<IReadOnlySet<Guid>>(found);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
        }
        catch (TaskCanceledException)
        {
            return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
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
                return new Dictionary<Guid, string>();
            }

            ProductLookupDto[] items =
                await response.Content.ReadFromJsonAsync<ProductLookupDto[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (TaskCanceledException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<Guid, string>();
        }
    }

    private sealed record ProductLookupDto(Guid Id, string? Name);
}