using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Customers;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Http;

internal sealed class StoreVendorBranchClient(
    HttpClient httpClient,
    IHttpContextAccessor httpContextAccessor) : IStoreVendorBranchClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<Guid>>> GetVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty || httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(StockErrors.StoreRequired);
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"v1/stores/{storeId:D}/vendor-branches");
            string? bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrWhiteSpace(bearer)
                && AuthenticationHeaderValue.TryParse(bearer, out AuthenticationHeaderValue? header)
                && header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(header.Parameter))
            {
                request.Headers.Authorization = header;
            }

            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return Result.Failure<IReadOnlyList<Guid>>(StockErrors.StoreNotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<Guid>();
            }

            StoreVendorBranchDto[] items =
                await response.Content.ReadFromJsonAsync<StoreVendorBranchDto[]>(Json, cancellationToken) ?? [];

            return items
                .Select(item => item.VendorBranchId)
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray();
        }
        catch (HttpRequestException)
        {
            return Array.Empty<Guid>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<Guid>();
        }
        catch (JsonException)
        {
            return Array.Empty<Guid>();
        }
    }

    private sealed record StoreVendorBranchDto(Guid VendorBranchId);
}
