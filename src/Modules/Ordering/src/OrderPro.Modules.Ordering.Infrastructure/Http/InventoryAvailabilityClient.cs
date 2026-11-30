using OrderPro.Modules.Ordering.Domain.Carts;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class InventoryAvailabilityClient(HttpClient http) : IInventoryAvailabilityClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<(Guid ProductId, Guid VendorBranchId), decimal>> GetAvailableManyAsync(
        Guid storeId,
        IReadOnlyCollection<(Guid ProductId, Guid VendorBranchId)> products,
        string bearer,
        CancellationToken cancellationToken)
    {
        var available = new Dictionary<(Guid ProductId, Guid VendorBranchId), decimal>();
        foreach (IGrouping<Guid, (Guid ProductId, Guid VendorBranchId)> branch in products
            .Distinct().GroupBy(product => product.VendorBranchId))
        {
            foreach ((Guid ProductId, Guid VendorBranchId)[] batch in branch.Chunk(500))
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, "v1/inventory/products/availability")
                    {
                        Content = JsonContent.Create(new
                        {
                            StoreId = storeId,
                            ProductIds = batch.Select(product => product.ProductId).ToArray(),
                            VendorBranchId = branch.Key
                        }, options: Json)
                    };
                    if (!string.IsNullOrWhiteSpace(bearer))
                    {
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
                    }

                    using HttpResponseMessage response = await http.SendAsync(
                        request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        continue;
                    }

                    StoreProductAvailabilityRow[]? rows = await response.Content.ReadFromJsonAsync<StoreProductAvailabilityRow[]>(
                        Json, cancellationToken);
                    foreach (StoreProductAvailabilityRow row in rows ?? [])
                    {
                        if (batch.Any(product => product.ProductId == row.ProductId))
                        {
                            available[(row.ProductId, branch.Key)] = row.Available;
                        }
                    }
                }
                catch (HttpRequestException)
                {
                    // An unavailable branch cannot supply a suggestion.
                }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // An unavailable branch cannot supply a suggestion.
                }
                catch (JsonException)
                {
                    // An incomplete response cannot prove stock for this batch.
                }
            }
        }

        return available;
    }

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

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                return Result.Failure<decimal>(CartErrors.InventoryForbidden);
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
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<decimal>(CartErrors.InventoryUnavailable);
        }
    }

    private sealed record StoreProductAvailabilityDto(decimal Available);
    private sealed record StoreProductAvailabilityRow(Guid ProductId, decimal Available);
}
