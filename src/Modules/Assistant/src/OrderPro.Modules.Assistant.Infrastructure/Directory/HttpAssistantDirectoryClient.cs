using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Directory;

namespace OrderPro.Modules.Assistant.Infrastructure.Directory;

internal sealed class HttpAssistantDirectoryClient(IHttpClientFactory httpClientFactory) : IAssistantDirectoryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string bearer,
        CancellationToken cancellationToken) =>
        GetNamedAsync("Assistant.Customers", "v1/customers/by-ids", customerIds, bearer, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        string bearer,
        CancellationToken cancellationToken) =>
        GetNamedAsync("Assistant.Customers", "v1/stores/by-ids", storeIds, bearer, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        string bearer,
        CancellationToken cancellationToken) =>
        GetNamedAsync("Assistant.Identity", "v1/users/by-ids", userIds, bearer, cancellationToken, users: true);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamedAsync(
        string clientName,
        string path,
        IReadOnlyList<Guid> ids,
        string bearer,
        CancellationToken cancellationToken,
        bool users = false)
    {
        Guid[] distinct = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinct.Length == 0 || string.IsNullOrWhiteSpace(bearer))
        {
            return new Dictionary<Guid, string>();
        }

        HttpClient client = httpClientFactory.CreateClient(clientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { ids = distinct }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            NamedRow[] rows = await response.Content.ReadFromJsonAsync<NamedRow[]>(Json, cancellationToken) ?? [];
            return rows
                .Where(row => row.Id != Guid.Empty)
                .GroupBy(row => row.Id)
                .ToDictionary(group => group.Key, group => DisplayName(group.First(), users));
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<Guid, string>();
        }
    }

    private static string DisplayName(NamedRow row, bool users)
    {
        if (!string.IsNullOrWhiteSpace(row.Name))
        {
            return row.Name.Trim();
        }

        if (!users)
        {
            return string.Empty;
        }

        return $"{row.FirstName} {row.LastName}".Trim();
    }

    private sealed record NamedRow(Guid Id, string? Name, string? FirstName, string? LastName);
}
