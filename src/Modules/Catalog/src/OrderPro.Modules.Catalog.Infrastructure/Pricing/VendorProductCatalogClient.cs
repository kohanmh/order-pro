using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Pricing;

internal sealed class VendorProductCatalogClient(HttpClient httpClient) : IVendorProductCatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<Guid>>> GetProductIdsAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.VendorCatalogUnavailable);
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(
                $"v1/pricing/vendors/{vendorId:D}/products",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.VendorCatalogUnavailable);
            }

            Guid[] ids = await response.Content.ReadFromJsonAsync<Guid[]>(Json, cancellationToken) ?? [];
            return ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.VendorCatalogUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.VendorCatalogUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.VendorCatalogUnavailable);
        }
    }
}
