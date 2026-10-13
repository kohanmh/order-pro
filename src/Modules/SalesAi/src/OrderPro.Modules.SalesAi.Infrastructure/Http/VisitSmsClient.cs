using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class VisitSmsClient(HttpClient httpClient) : IVisitSmsClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> EnqueueAsync(
        Guid userId,
        string message,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || httpClient.BaseAddress is null)
        {
            return false;
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/notification/sms",
                new
                {
                    userIds = new[] { userId },
                    message,
                    idempotencyKey,
                    purpose = 2
                },
                Json,
                cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
