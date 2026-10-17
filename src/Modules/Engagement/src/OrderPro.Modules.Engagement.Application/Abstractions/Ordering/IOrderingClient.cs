using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

public interface IOrderingClient
{
    Task<Result> EnsureOrderItemsBelongToOrderAsync(
        Guid orderId,
        IReadOnlyList<Guid> orderItemIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, OrderItemSnapshot>> GetOrderItemsAsync(
        IReadOnlyList<Guid> orderItemIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}

public sealed record OrderItemSnapshot(
    Guid Id,
    Guid ProductId,
    string Name,
    int Quantity,
    decimal UnitPrice);

