using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class UserDirectoryClient(HttpClient http) : IUserDirectoryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, UserDirectoryItem>> GetByIdsAsync(
        IReadOnlyList<Guid> userIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0 || string.IsNullOrWhiteSpace(accessToken) || http.BaseAddress is null)
        {
            return new Dictionary<Guid, UserDirectoryItem>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/users/by-ids")
        {
            Content = JsonContent.Create(new { ids = userIds }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, UserDirectoryItem>();
            }

            UserDirectoryItem[] items =
                await response.Content.ReadFromJsonAsync<UserDirectoryItem[]>(Json, cancellationToken) ?? [];
            return items.Where(item => item.Id != Guid.Empty).ToDictionary(item => item.Id);
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, UserDirectoryItem>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, UserDirectoryItem>();
        }
    }
}
