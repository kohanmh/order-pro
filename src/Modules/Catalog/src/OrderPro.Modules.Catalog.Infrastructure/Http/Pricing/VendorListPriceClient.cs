using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Pricing;

internal sealed class VendorListPriceClient(HttpClient httpClient) : IVendorListPriceClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<CatalogVendorListPrice>>> GetAsync(
        IReadOnlyList<CatalogVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return Array.Empty<CatalogVendorListPrice>();
        }

        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlyList<CatalogVendorListPrice>>(ProductErrors.VendorCatalogUnavailable);
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/pricing/vendor-list-prices",
                new
                {
                    items,
                    vendorId,
                    customerId,
                    storeId
                },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<CatalogVendorListPrice>>(ProductErrors.VendorCatalogUnavailable);
            }

            CatalogVendorListPrice[] body =
                await response.Content.ReadFromJsonAsync<CatalogVendorListPrice[]>(Json, cancellationToken) ?? [];
            return body
                .Where(item => item.ProductId != Guid.Empty)
                .GroupBy(item => item.ProductId)
                .Select(group => group.First())
                .ToArray();
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<CatalogVendorListPrice>>(ProductErrors.VendorCatalogUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<CatalogVendorListPrice>>(ProductErrors.VendorCatalogUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyList<CatalogVendorListPrice>>(ProductErrors.VendorCatalogUnavailable);
        }
    }
}
