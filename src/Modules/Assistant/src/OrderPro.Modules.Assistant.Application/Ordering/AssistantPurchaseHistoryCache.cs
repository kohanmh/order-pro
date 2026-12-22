using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Ordering;

/// <summary>
/// Request-scoped memo for identical purchase-history reads in one assistant turn.
/// Failures are not stored, so a later call can retry.
/// </summary>
internal sealed class AssistantPurchaseHistoryCache(IOrderingPurchaseHistoryApi inner) : IOrderingPurchaseHistoryApi
{
    private readonly Dictionary<(Guid Actor, Guid Customer, Guid Store, int? Period), Result<IReadOnlyList<OrderingTypicalBasketLine>>> typical = [];
    private readonly Dictionary<(Guid Actor, Guid Customer, Guid Store), Result<OrderingNeighbourhoodBasket>> neighbourhood = [];

    public async Task<Result<IReadOnlyList<OrderingTypicalBasketLine>>> GetTypicalBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int? periodDays,
        CancellationToken cancellationToken = default)
    {
        (Guid Actor, Guid Customer, Guid Store, int? Period) key = (actorUserId, customerId, storeId, periodDays);
        if (typical.TryGetValue(key, out Result<IReadOnlyList<OrderingTypicalBasketLine>>? cached))
        {
            return cached;
        }

        Result<IReadOnlyList<OrderingTypicalBasketLine>> result = await inner.GetTypicalBasketAsync(
            actorUserId,
            customerId,
            storeId,
            periodDays,
            cancellationToken);
        if (result.IsSuccess)
        {
            typical[key] = result;
        }

        return result;
    }

    public async Task<Result<OrderingNeighbourhoodBasket>> GetNeighbourhoodBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        (Guid Actor, Guid Customer, Guid Store) key = (actorUserId, customerId, storeId);
        if (neighbourhood.TryGetValue(key, out Result<OrderingNeighbourhoodBasket>? cached))
        {
            return cached;
        }

        Result<OrderingNeighbourhoodBasket> result = await inner.GetNeighbourhoodBasketAsync(
            actorUserId,
            customerId,
            storeId,
            cancellationToken);
        if (result.IsSuccess)
        {
            neighbourhood[key] = result;
        }

        return result;
    }
}
