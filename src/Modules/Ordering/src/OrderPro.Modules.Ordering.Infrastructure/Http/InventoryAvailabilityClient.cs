using System.Net.Http.Headers;
using System.Net.Http.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class InventoryAvailabilityClient(HttpClient http) : IInventoryAvailabilityClient
{
    public async Task<Result<decimal>> GetAvailableAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId,
        string bearer,
        CancellationToken cancellationToken)
    {
        string path = $"v1/inventory/products/{productId:D}/availability?storeId={storeId:D}";
        if (vendorBranchId is Guid branchId && branchId != Guid.Empty)
        {
            path += $"&vendorBranchId={branchId:D}";
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        StoreProductAvailabilityDto? body =
            await response.Content.ReadFromJsonAsync<StoreProductAvailabilityDto>(cancellationToken);

        return !response.IsSuccessStatusCode || body is null
            ? Result.Failure<decimal>(CartErrors.OutOfStock)
            : body.Available;
    }

    private sealed record StoreProductAvailabilityDto(decimal Available);
}
