using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;

namespace OrderPro.Modules.FieldSales.Infrastructure.Http.Customers;

internal sealed class CustomerStoreDirectoryClient(HttpClient httpClient) : ICustomerStoreDirectory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customers/by-ids", customerIds, accessToken, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/stores/by-ids", storeIds, accessToken, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string path,
        IReadOnlyList<Guid> ids,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(id => id != Guid.Empty).Distinct()];
        if (distinct.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { ids = distinct }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            NamedLookupDto[] items =
                await response.Content.ReadFromJsonAsync<NamedLookupDto[]>(Json, cancellationToken) ?? [];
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

    private sealed record NamedLookupDto(Guid Id, string? Name);
}
