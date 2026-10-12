using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

public interface IOrderingClient
{
    Task<Result> EnsureOrderItemsBelongToOrderAsync(
        Guid orderId,
        IReadOnlyList<Guid> orderItemIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}
