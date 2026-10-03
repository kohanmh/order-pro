using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;

namespace OrderPro.Modules.Finance.Infrastructure.Customers;

internal sealed class CustomerFinancialAccessClient(HttpClient httpClient) : ICustomerFinancialAccessClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> CanAccessAsync(
        Guid customerId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || customerId == Guid.Empty)
        {
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/me/customers/{customerId:D}/financial-access");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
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

    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = customerIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/customers/by-ids")
        {
            Content = JsonContent.Create(new { ids }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            CustomerNameDto[] items =
                await response.Content.ReadFromJsonAsync<CustomerNameDto[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, string>();
        }
    }

    private sealed record CustomerNameDto(Guid Id, string? Name);
}
