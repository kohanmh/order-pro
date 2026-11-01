using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.FieldSales;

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
                return Result.Failure<VisitorSalesScope>(ProductErrors.VisitorSalesScopeUnavailable);
            }

            ScopeResponse? payload = await response.Content.ReadFromJsonAsync<ScopeResponse>(Json, cancellationToken);
            if (payload is null)
            {
                return Result.Failure<VisitorSalesScope>(ProductErrors.VisitorSalesScopeUnavailable);
            }

            return new VisitorSalesScope(
                payload.Restricted,
                payload.SalesLineId,
                payload.VendorBranchId,
                (payload.ProductIds ?? []).Where(id => id != Guid.Empty).ToHashSet());
        }
        catch (HttpRequestException)
        {
            return Result.Failure<VisitorSalesScope>(ProductErrors.VisitorSalesScopeUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<VisitorSalesScope>(ProductErrors.VisitorSalesScopeUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<VisitorSalesScope>(ProductErrors.VisitorSalesScopeUnavailable);
        }
    }

    private sealed record ScopeResponse(
        bool Restricted,
        Guid? SalesLineId,
        IReadOnlyList<Guid>? ProductIds,
        Guid? VendorBranchId);
}
