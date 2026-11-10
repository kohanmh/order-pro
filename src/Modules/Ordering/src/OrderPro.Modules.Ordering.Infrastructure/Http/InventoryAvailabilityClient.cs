using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class InventoryAvailabilityClient(HttpClient http) : IInventoryAvailabilityClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (!string.IsNullOrWhiteSpace(bearer))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            }

            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Result.Failure<decimal>(CartErrors.InventoryForbidden);
            }

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                return Result.Failure<decimal>(
                    Error.Unauthorized("Inventory.Unauthorized", "Inventory availability requires a valid customer session"));
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
            }

            StoreProductAvailabilityDto? body =
                await response.Content.ReadFromJsonAsync<StoreProductAvailabilityDto>(Json, cancellationToken);

            return body is null
                ? Result.Failure<decimal>(CartErrors.InventoryUnavailable)
                : body.Available;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
    }

    private sealed record StoreProductAvailabilityDto(decimal Available);
}
