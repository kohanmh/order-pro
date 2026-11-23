using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Domain.Homepage;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Http;

internal sealed class AudienceCategoryLookupClient(HttpClient httpClient) : IAudienceCategoryLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customers/by-ids", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customer-categories/by-ids", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/store-categories/by-ids", ids, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string path,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinct.Length == 0 || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                path,
                new { ids = distinct },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            AudienceCategoryLookupItem[] items =
                await response.Content.ReadFromJsonAsync<AudienceCategoryLookupItem[]>(Json, cancellationToken) ?? [];

            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, string>();
        }
    }

    public Task<Result<IReadOnlyList<Guid>>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        customerId == Guid.Empty
            ? Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]))
            : ReadIdsAsync($"v1/customers/{customerId}/categories", cancellationToken);

    public Task<Result<IReadOnlyList<Guid>>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        storeId == Guid.Empty
            ? Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]))
            : ReadIdsAsync($"v1/stores/{storeId}/categories", cancellationToken);

    public async Task<Result<bool>> IsActiveStoreForCustomerAsync(
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<bool>(HomepageSectionErrors.AudienceUnavailable);
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(
                $"v1/me/customers/{customerId}/stores",
                cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return Result.Failure<bool>(ProductErrors.CustomerNotFound(customerId));
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<bool>(HomepageSectionErrors.AudienceUnavailable);
            }

            AccessibleStoreRow[] stores =
                await response.Content.ReadFromJsonAsync<AccessibleStoreRow[]>(Json, cancellationToken) ?? [];
            return stores.Any(store => store.Id == storeId);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<bool>(HomepageSectionErrors.AudienceUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<bool>(HomepageSectionErrors.AudienceUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<bool>(HomepageSectionErrors.AudienceUnavailable);
        }
    }

    public async Task<Result<bool>> HasPositiveStockAsync(
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty || productId == Guid.Empty)
        {
            return false;
        }

        Result<IReadOnlyDictionary<Guid, bool>> map = await GetPositiveStockMapAsync(
            storeId,
            [productId],
            cancellationToken);
        if (map.IsFailure)
        {
            return Result.Failure<bool>(map.Error);
        }

        return map.Value.TryGetValue(productId, out bool available) && available;
    }

    public async Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = productIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (storeId == Guid.Empty || ids.Length == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, bool>>(HomepageSectionErrors.AudienceUnavailable);
        }

        const int chunkSize = 500;
        if (ids.Length <= chunkSize)
        {
            return await FetchPositiveStockChunkAsync(storeId, ids, cancellationToken);
        }

        List<Guid[]> chunks = [];
        for (int offset = 0; offset < ids.Length; offset += chunkSize)
        {
            chunks.Add(ids.AsSpan(offset, Math.Min(chunkSize, ids.Length - offset)).ToArray());
        }

        Result<IReadOnlyDictionary<Guid, bool>>[] chunkResults =
            await Task.WhenAll(chunks.Select(chunk => FetchPositiveStockChunkAsync(storeId, chunk, cancellationToken)));

        Dictionary<Guid, bool> merged = new(ids.Length);
        foreach (Result<IReadOnlyDictionary<Guid, bool>> chunkResult in chunkResults)
        {
            if (chunkResult.IsFailure)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, bool>>(chunkResult.Error);
            }

            foreach ((Guid productId, bool available) in chunkResult.Value)
            {
                merged[productId] = available;
            }
        }

        return merged;
    }

    public async Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<BranchProductAvailabilityScope> branchProducts,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return new Dictionary<Guid, bool>();
        }

        BranchProductAvailabilityScope[] scopes =
        [
            .. (branchProducts ?? [])
                .Where(scope => scope.VendorBranchId != Guid.Empty && scope.ProductIds is not null)
                .GroupBy(scope => scope.VendorBranchId)
                .Select(group => new BranchProductAvailabilityScope(
                    group.Key,
                    [.. group.SelectMany(scope => scope.ProductIds).Where(id => id != Guid.Empty).Distinct()]))
                .Where(scope => scope.ProductIds.Count > 0)
        ];
        if (scopes.Length == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        const int chunkSize = 500;
        var requests = new List<(Guid VendorBranchId, Guid[] ProductIds)>();
        foreach (BranchProductAvailabilityScope scope in scopes)
        {
            for (int offset = 0; offset < scope.ProductIds.Count; offset += chunkSize)
            {
                requests.Add((
                    scope.VendorBranchId,
                    scope.ProductIds.Skip(offset).Take(chunkSize).ToArray()));
            }
        }

        Result<IReadOnlyDictionary<Guid, bool>>[] results = await Task.WhenAll(
            requests.Select(request => FetchPositiveStockChunkAsync(
                storeId,
                request.ProductIds,
                cancellationToken,
                request.VendorBranchId)));

        var merged = scopes
            .SelectMany(scope => scope.ProductIds)
            .Distinct()
            .ToDictionary(productId => productId, _ => false);
        foreach (Result<IReadOnlyDictionary<Guid, bool>> result in results)
        {
            if (result.IsFailure)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, bool>>(result.Error);
            }

            foreach ((Guid productId, bool available) in result.Value)
            {
                merged[productId] = merged.GetValueOrDefault(productId) || available;
            }
        }

        return merged;
    }

    private async Task<Result<IReadOnlyDictionary<Guid, bool>>> FetchPositiveStockChunkAsync(
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken,
        Guid? vendorBranchId = null)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/inventory/products/availability",
                new { storeId, productIds, vendorBranchId },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, bool>>(HomepageSectionErrors.AudienceUnavailable);
            }

            AvailabilityRow[] rows =
                await response.Content.ReadFromJsonAsync<AvailabilityRow[]>(Json, cancellationToken) ?? [];
            return rows
                .Where(row => row.ProductId != Guid.Empty)
                .GroupBy(row => row.ProductId)
                .ToDictionary(group => group.Key, group => group.First().Available > 0);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, bool>>(HomepageSectionErrors.AudienceUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, bool>>(HomepageSectionErrors.AudienceUnavailable);
        }
    }

    private async Task<Result<IReadOnlyList<Guid>>> ReadIdsAsync(
        string path,
        CancellationToken cancellationToken)
    {
        Result<IdRow[]> rows = await ReadAsync<IdRow[]>(path, cancellationToken);
        if (rows.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(rows.Error);
        }

        return rows.Value.Select(row => row.Id).Where(id => id != Guid.Empty).Distinct().ToArray();
    }

    private async Task<Result<T>> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable);
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable);
            }

            T? body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
            return body is null
                ? Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable)
                : body;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<T>(HomepageSectionErrors.AudienceUnavailable);
        }
    }

    private sealed record IdRow(Guid Id);

    private sealed record AccessibleStoreRow(Guid Id);

    private sealed record AvailabilityRow(Guid ProductId, decimal Available);
}
