using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class CustomerDirectoryClient(HttpClient httpClient) : ICustomerDirectoryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customers/by-ids", customerIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/stores/by-ids", storeIds, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string path,
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(id => id != Guid.Empty).Distinct()];
        if (distinct.Length == 0 || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                path,
                new { ids = distinct },
                Json,
                cancellationToken);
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
