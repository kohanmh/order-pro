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

    public async Task<bool> CanAccessStoreAsync(
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(
                $"v1/me/customers/{customerId:D}/stores",
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            string payload = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(payload) ? "[]" : payload);
            JsonElement root = Unwrap(document.RootElement);
            return root.ValueKind == JsonValueKind.Array
                && root.EnumerateArray().Any(item =>
                    item.TryGetProperty("id", out JsonElement id)
                    && Guid.TryParse(id.GetString(), out Guid parsed)
                    && parsed == storeId);
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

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

    private static JsonElement Unwrap(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return root;
        }

        if (root.TryGetProperty("items", out JsonElement items))
        {
            return items;
        }

        if (!root.TryGetProperty("data", out JsonElement data))
        {
            return root;
        }

        return data.ValueKind == JsonValueKind.Object && data.TryGetProperty("items", out JsonElement nested)
            ? nested
            : data;
    }
}
