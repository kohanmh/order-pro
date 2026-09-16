using System.Net.Http.Headers;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;

namespace OrderPro.Modules.Finance.Infrastructure.Customers;

internal sealed class CustomerFinancialAccessClient(HttpClient httpClient) : ICustomerFinancialAccessClient
{
    public async Task<bool> CanAccessAsync(
        Guid customerId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || customerId == Guid.Empty)
        {
            return false;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"v1/me/customers/{customerId:D}/financial-access");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
