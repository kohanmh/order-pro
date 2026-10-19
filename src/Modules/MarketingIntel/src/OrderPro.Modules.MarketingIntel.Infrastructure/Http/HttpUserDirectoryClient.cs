using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpUserDirectoryClient(HttpClient http, IHttpContextAccessor httpContextAccessor)
    : IUserDirectoryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. userIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || http.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/users/by-ids")
            {
                Content = JsonContent.Create(new { ids }, options: Json)
            };
            BearerForwarder.Apply(request, httpContextAccessor);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            UserLookupDto[] items =
                await response.Content.ReadFromJsonAsync<UserLookupDto[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(
                    group => group.Key,
                    group => $"{group.First().FirstName} {group.First().LastName}".Trim());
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

    private sealed record UserLookupDto(Guid Id, string? FirstName, string? LastName);
}
