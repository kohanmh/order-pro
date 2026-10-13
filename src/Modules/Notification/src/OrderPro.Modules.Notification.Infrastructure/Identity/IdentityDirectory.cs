using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Identity;

internal sealed class IdentityDirectory(HttpClient http, IOptions<IdentityDirectoryOptions> options) : IIdentityDirectory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<DirectoryContact>>> GetContactsAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<DirectoryContact>>([]);
        }

        try
        {
            using HttpRequestMessage request = Internal(HttpMethod.Post, "v1/identity/internal/notification-contacts");
            request.Content = JsonContent.Create(new { userIds }, options: Json);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable);
            }

            List<DirectoryContact>? payload =
                await response.Content.ReadFromJsonAsync<List<DirectoryContact>>(Json, cancellationToken);
            return Result.Success<IReadOnlyList<DirectoryContact>>(payload ?? []);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable);
        }
    }

    public async Task<Result<IReadOnlyList<DirectorySubscription>>> GetActiveSubscriptionsAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpRequestMessage request = Internal(
                HttpMethod.Get,
                $"v1/identity/internal/push-subscriptions?afterId={afterId:D}&take={take}");
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<DirectorySubscription>>(NotificationErrors.DirectoryUnavailable);
            }

            List<DirectorySubscription>? payload =
                await response.Content.ReadFromJsonAsync<List<DirectorySubscription>>(Json, cancellationToken);
            return Result.Success<IReadOnlyList<DirectorySubscription>>(payload ?? []);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<DirectorySubscription>>(NotificationErrors.DirectoryUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<DirectorySubscription>>(NotificationErrors.DirectoryUnavailable);
        }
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
