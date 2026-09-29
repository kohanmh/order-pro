using System.Net.Http.Headers;
using System.Net.Http.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Domain;

namespace OrderPro.Modules.Engagement.Infrastructure.Notifications;

internal sealed class NotificationHttpClient(HttpClient httpClient) : INotificationClient
{
    public async Task<Result<int>> EnqueuePushAsync(
        bool broadcast,
        IReadOnlyList<Guid> userIds,
        string title,
        string body,
        string? clickPath,
        string? mediaPath,
        string correlationId,
        string idempotencyKey,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<int>(EngagementErrors.AccessTokenRequired);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/notification/push");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new
        {
            userIds,
            broadcast,
            title,
            body,
            clickPath,
            mediaPath,
            correlationId,
            idempotencyKey
        });

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<int>(EngagementErrors.NotificationUnavailable);
            }

            QueueResponse? payload = await response.Content.ReadFromJsonAsync<QueueResponse>(cancellationToken);
            return payload?.Queued ?? 0;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<int>(EngagementErrors.NotificationUnavailable);
        }
    }

    private sealed record QueueResponse(int Queued);
}
