using OrderPro.Modules.Catalog.Domain.Products;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Pricing;

internal sealed class VendorProductCatalogClient(HttpClient httpClient) : IVendorProductCatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<Guid>>> GetProductIdsAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default)
        => await GetAsync($"v1/pricing/vendors/{vendorId:D}/products", vendorId, cancellationToken);

    public async Task<Result<IReadOnlyList<Guid>>> GetBranchProductIdsAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default)
        => await GetAsync(
            $"v1/pricing/vendor-branches/{vendorBranchId:D}/products",
            vendorBranchId,
            cancellationToken);

    private async Task<Result<IReadOnlyList<Guid>>> GetAsync(
        string relativeUrl,
        Guid scopeId,
        CancellationToken cancellationToken)
    {
        if (scopeId == Guid.Empty)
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
                relativeUrl,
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
