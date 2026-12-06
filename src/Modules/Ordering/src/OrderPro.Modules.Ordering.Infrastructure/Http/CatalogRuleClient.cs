using OrderPro.Modules.Ordering.Domain;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class CatalogRuleClient(HttpClient http) : ICatalogRuleClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (!storeId.HasValue)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogStoreRequired);
        }

        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                new Dictionary<Guid, CatalogDiscountFacts>());
        }

        var allFacts = new Dictionary<Guid, CatalogDiscountFacts>(ids.Length);
        foreach (Guid[] batch in ids.Chunk(100))
        {
            Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
                await GetManyBatchAsync(batch, customerId, storeId.Value, bearer, cancellationToken);
            if (result.IsFailure)
            {
                return result;
            }

            foreach ((Guid productId, CatalogDiscountFacts facts) in result.Value)
            {
                allFacts[productId] = facts;
            }
        }

        return allFacts;
    }

    private async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyBatchAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "v1/catalog/products/discount-facts");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            request.Content = JsonContent.Create(new
            {
                ProductIds = productIds,
                CustomerId = customerId,
                StoreId = storeId
            }, options: Json);
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                    OrderingErrors.CatalogFactsFailed);
            }

            CatalogDiscountFacts[]? facts =
                await response.Content.ReadFromJsonAsync<CatalogDiscountFacts[]>(Json, cancellationToken);
            if (facts is null)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                    OrderingErrors.CatalogFactsFailed);
            }

            var indexed = facts
                .GroupBy(item => item.ProductId)
                .ToDictionary(group => group.Key, group => group.First());
            if (productIds.Any(id => !indexed.ContainsKey(id)))
            {
                return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                    OrderingErrors.CatalogFactsFailed);
            }
            return Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(indexed);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogFactsFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogFactsFailed);
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogFactsFailed);
        }
    }

    public async Task<Result<IReadOnlyList<Guid>>> GetPermittedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        string bearer,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "v1/catalog/products/permitted-ids");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            request.Content = JsonContent.Create(new { ProductIds = ids }, options: Json);
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed);
            }

            Guid[]? permitted =
                await response.Content.ReadFromJsonAsync<Guid[]>(Json, cancellationToken);
            return permitted is null
                ? Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed)
                : Result.Success<IReadOnlyList<Guid>>(
                    [.. permitted.Where(id => id != Guid.Empty).Distinct()]);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed);
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed);
        }
    }

    public async Task<Result<CatalogDiscountFacts>> GetAsync(
        Guid productId,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (!storeId.HasValue)
        {
            return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogStoreRequired);
        }

        try
        {
            string path =
                $"v1/catalog/products/{productId:D}/discount-facts?customerId={customerId:D}&storeId={storeId.Value:D}";
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed);
            }

            CatalogDiscountFacts? facts =
                await response.Content.ReadFromJsonAsync<CatalogDiscountFacts>(Json, cancellationToken);
            return facts is null
                ? Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed)
                : facts;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed);
        }
        catch (JsonException)
        {
            return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed);
        }
    }
}
