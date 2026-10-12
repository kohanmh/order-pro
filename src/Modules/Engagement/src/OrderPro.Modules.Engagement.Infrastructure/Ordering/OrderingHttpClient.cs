using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Ordering;

internal sealed class OrderingHttpClient(HttpClient httpClient) : IOrderingClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result> EnsureOrderItemsBelongToOrderAsync(
        Guid orderId,
        IReadOnlyList<Guid> orderItemIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (orderItemIds.Count == 0)
        {
            return Result.Success();
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure(EngagementErrors.AccessTokenRequired);
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"v1/ordering/admin/order-items?orderId={orderId:D}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Result.Failure(EngagementErrors.CustomersUnavailable);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure(EngagementErrors.AccessTokenRequired);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }

            OrderItemRow[]? items;
            try
            {
                items = await response.Content.ReadFromJsonAsync<OrderItemRow[]>(JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }

            var belonging = (items ?? [])
                .Where(x => x.OrderId == orderId)
                .Select(x => x.Id)
                .ToHashSet();

            return orderItemIds.All(belonging.Contains)
                ? Result.Success()
                : Result.Failure(DiscountErrors.OrderItemOrderMismatch);
        }
    }

    private sealed record OrderItemRow(Guid Id, Guid OrderId);
}
