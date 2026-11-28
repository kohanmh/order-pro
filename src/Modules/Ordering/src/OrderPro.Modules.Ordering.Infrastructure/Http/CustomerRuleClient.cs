using OrderPro.Modules.Ordering.Domain;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class CustomerRuleClient(HttpClient http) : ICustomerRuleClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<CustomerDiscountFacts>> GetAsync(
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            string path = $"v1/customers/{customerId:D}/discount-audience"
                + (storeId.HasValue ? $"?storeId={storeId.Value:D}" : string.Empty);
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
            }

            CustomerDiscountFacts? facts =
                await response.Content.ReadFromJsonAsync<CustomerDiscountFacts>(Json, cancellationToken);
            return facts is null
                ? Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed)
                : facts;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
        }
        catch (JsonException)
        {
            return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
        }
    }
}