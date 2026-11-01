using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Infrastructure.FieldSales;

internal sealed class VisitorSalesScopeClient(HttpClient httpClient) : IVisitorSalesScopeClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<VisitorSalesScope>> GetAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(
                "v1/fieldsales/sales-line-scope",
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<VisitorSalesScope>(PricingErrors.VisitorSalesScopeUnavailable);
            }

            ScopeResponse? payload = await response.Content.ReadFromJsonAsync<ScopeResponse>(Json, cancellationToken);
            if (payload is null)
            {
                return Result.Failure<VisitorSalesScope>(PricingErrors.VisitorSalesScopeUnavailable);
            }

            return new VisitorSalesScope(
                payload.Restricted,
                payload.SalesLineId,
                payload.VendorBranchId,
                (payload.ProductIds ?? []).Where(id => id != Guid.Empty).ToHashSet());
        }
        catch (HttpRequestException)
        {
            return Result.Failure<VisitorSalesScope>(PricingErrors.VisitorSalesScopeUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<VisitorSalesScope>(PricingErrors.VisitorSalesScopeUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<VisitorSalesScope>(PricingErrors.VisitorSalesScopeUnavailable);
        }
    }

    private sealed record ScopeResponse(
        bool Restricted,
        Guid? SalesLineId,
        IReadOnlyList<Guid>? ProductIds,
        Guid? VendorBranchId);
}
