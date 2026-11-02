using System.Net.Http.Headers;
using System.Net.Http.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class CatalogRuleClient(HttpClient http) : ICatalogRuleClient
{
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

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "v1/catalog/products/discount-facts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = JsonContent.Create(new
        {
            ProductIds = productIds,
            CustomerId = customerId,
            StoreId = storeId.Value
        });
        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        CatalogDiscountFacts[]? facts =
            await response.Content.ReadFromJsonAsync<CatalogDiscountFacts[]>(cancellationToken);
        return !response.IsSuccessStatusCode || facts is null
            ? Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogFactsFailed)
            : facts.GroupBy(item => item.ProductId).ToDictionary(group => group.Key, group => group.First());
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

        string path =
            $"v1/catalog/products/{productId:D}/discount-facts?customerId={customerId:D}&storeId={storeId.Value:D}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        CatalogDiscountFacts? facts = await response.Content.ReadFromJsonAsync<CatalogDiscountFacts>(cancellationToken);
        return !response.IsSuccessStatusCode || facts is null
            ? Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogFactsFailed)
            : facts;
    }
}
