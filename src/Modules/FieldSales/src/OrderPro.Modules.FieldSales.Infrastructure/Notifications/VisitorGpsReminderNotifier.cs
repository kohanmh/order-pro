using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.Notifications;

internal sealed class VisitorGpsReminderNotifier(
    HttpClient httpClient,
    IOptions<FieldSalesNotificationOptions> options) : IVisitorGpsReminderNotifier
{
    public async Task<Result> SendAsync(
        VisitorGpsReminderNotification notification,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/notification/internal/push")
        {
            Content = JsonContent.Create(notification)
        };
        request.Headers.TryAddWithoutValidation("X-Internal-Key", options.Value.InternalApiKey);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? Result.Success()
                : Result.Failure(VisitorErrors.NotificationUnavailable);
        }
        catch (HttpRequestException)
        {
            return Result.Failure(VisitorErrors.NotificationUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(VisitorErrors.NotificationUnavailable);
        }
    }
}
