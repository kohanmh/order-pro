using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi.OrderItems;

namespace OrderPro.Modules.Engagement.Infrastructure.Ordering;

internal sealed class OrderingPublicApiClient(IOrderingOrderItemDirectoryApi directory) : IOrderingClient
{
    public async Task<Result> EnsureOrderItemsBelongToOrderAsync(Guid orderId, IReadOnlyList<Guid> orderItemIds,
        string accessToken, CancellationToken cancellationToken = default)
    {
        if (orderItemIds.Count == 0)
        {
            return Result.Success();
        }
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure(EngagementErrors.AccessTokenRequired);
        }

        try
        {
            Result<IReadOnlyList<OrderingOrderItemDirectoryRow>> result = await directory.ListForOrderAsync(orderId, cancellationToken);
            if (result.IsFailure)
            {
                return Result.Failure(result.Error.Type is ErrorType.Forbidden or ErrorType.Unauthorized
                    ? EngagementErrors.AccessTokenRequired : EngagementErrors.CustomersUnavailable);
            }

            HashSet<Guid> belonging = [.. result.Value.Where(row => row.OrderId == orderId).Select(row => row.Id)];
            return orderItemIds.All(belonging.Contains) ? Result.Success() : Result.Failure(DiscountErrors.OrderItemOrderMismatch);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Result.Failure(EngagementErrors.CustomersUnavailable);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, OrderItemSnapshot>> GetOrderItemsAsync(IReadOnlyList<Guid> orderItemIds,
        string accessToken, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. orderItemIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken))
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }

        try
        {
            Result<IReadOnlyList<OrderingOrderItemDirectoryRow>> result = await directory.GetByIdsAsync(ids, cancellationToken);
            return result.IsFailure ? new Dictionary<Guid, OrderItemSnapshot>() :
                result.Value.Where(row => row.Id != Guid.Empty).GroupBy(row => row.Id)
                    .ToDictionary(group => group.Key, group =>
                    {
                        OrderingOrderItemDirectoryRow row = group.First();
                        return new OrderItemSnapshot(row.Id, row.ProductId, row.ProductNameSnapshot, row.Quantity, row.UnitPriceMinorUnits);
                    });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new Dictionary<Guid, OrderItemSnapshot>();
        }
    }
}