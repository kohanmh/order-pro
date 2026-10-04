using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;

namespace OrderPro.Modules.Catalog.Infrastructure.Http;

internal sealed class AudienceCategoryLookupClient(HttpClient httpClient) : IAudienceCategoryLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customers/by-ids", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/customer-categories/by-ids", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/store-categories/by-ids", ids, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string path,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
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

            AudienceCategoryLookupItem[] items =
                await response.Content.ReadFromJsonAsync<AudienceCategoryLookupItem[]>(Json, cancellationToken) ?? [];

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
}
