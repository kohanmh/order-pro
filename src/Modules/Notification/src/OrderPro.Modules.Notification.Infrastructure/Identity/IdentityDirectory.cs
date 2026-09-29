using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;

namespace OrderPro.Modules.Notification.Infrastructure.Identity;

internal sealed class IdentityDirectory(HttpClient http, IOptions<IdentityDirectoryOptions> options) : IIdentityDirectory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<DirectoryContact>> GetContactsAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        using HttpRequestMessage request = Internal(HttpMethod.Post, "v1/identity/internal/notification-contacts");
        request.Content = JsonContent.Create(new { userIds }, options: Json);
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        List<DirectoryContact>? payload =
            await response.Content.ReadFromJsonAsync<List<DirectoryContact>>(Json, cancellationToken);
        return payload ?? [];
    }

    public async Task<IReadOnlyList<DirectorySubscription>> GetActiveSubscriptionsAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = Internal(
            HttpMethod.Get,
            $"v1/identity/internal/push-subscriptions?afterId={afterId:D}&take={take}");
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        List<DirectorySubscription>? payload =
            await response.Content.ReadFromJsonAsync<List<DirectorySubscription>>(Json, cancellationToken);
        return payload ?? [];
    }

    public async Task DeactivateSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = Internal(
            HttpMethod.Post,
            $"v1/identity/internal/push-subscriptions/{subscriptionId:D}/deactivate");
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        _ = response.StatusCode;
    }

    private HttpRequestMessage Internal(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("X-Internal-Key", options.Value.InternalApiKey);
        return request;
    }
}

internal sealed class IdentityDirectoryOptions
{
    public const string SectionName = "Notification:Identity";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
