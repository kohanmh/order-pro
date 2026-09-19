using System.Net.Http.Headers;
using System.Net.Http.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class CustomerRuleClient(HttpClient http) : ICustomerRuleClient
{
    public async Task<Result<CustomerDiscountFacts>> GetAsync(
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        string path = $"v1/customers/{customerId:D}/discount-audience"
            + (storeId.HasValue ? $"?storeId={storeId.Value:D}" : string.Empty);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        CustomerDiscountFacts? facts =
            await response.Content.ReadFromJsonAsync<CustomerDiscountFacts>(cancellationToken);
        return !response.IsSuccessStatusCode || facts is null
            ? Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed)
            : facts;
    }
}
