using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Identity;

internal sealed class UserDirectoryClient(HttpClient httpClient) : IUserDirectoryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = userIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/users/by-ids")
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

            UserLookupDto[] items =
                await response.Content.ReadFromJsonAsync<UserLookupDto[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => FormatName(group.First()));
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

    private static string FormatName(UserLookupDto item)
    {
        string name = $"{item.FirstName} {item.LastName}".Trim();
        return name;
    }

    private sealed record UserLookupDto(Guid Id, string? FirstName, string? LastName);
}
