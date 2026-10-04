using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Catalog.Infrastructure.Http;

internal sealed class OrderMethodLookupClient(HttpClient httpClient) : IOrderMethodLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/ordering/admin/methods/payment", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("v1/ordering/admin/methods/delivery", ids, cancellationToken);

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
            using HttpResponseMessage response = await httpClient.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            OrderMethodLookupItem[] items =
                await response.Content.ReadFromJsonAsync<OrderMethodLookupItem[]>(Json, cancellationToken) ?? [];

            HashSet<Guid> wanted = [.. distinct];
            return items
                .Where(item => wanted.Contains(item.Id))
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

    private sealed record OrderMethodLookupItem(Guid Id, string? Name);
}
