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

    public async Task<IReadOnlyDictionary<Guid, OrderItemSnapshot>> GetOrderItemsAsync(
        IReadOnlyList<Guid> orderItemIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. orderItemIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken))
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/ordering/admin/order-items/by-ids")
        {
            Content = JsonContent.Create(new { ids }, options: JsonOptions)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, OrderItemSnapshot>();
            }

            OrderItemLookupRow[] items =
                await response.Content.ReadFromJsonAsync<OrderItemLookupRow[]>(JsonOptions, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(
                    group => group.Key,
                    group =>
                    {
                        OrderItemLookupRow row = group.First();
                        return new OrderItemSnapshot(
                            row.Id,
                            row.ProductId,
                            row.ProductNameSnapshot ?? string.Empty,
                            row.Quantity,
                            row.UnitPriceMinorUnits);
                    });
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }
        catch (JsonException)
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }
    }

    private sealed record OrderItemRow(Guid Id, Guid OrderId);

    private sealed record OrderItemLookupRow(
        Guid Id,
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        string? ProductNameSnapshot);
}
