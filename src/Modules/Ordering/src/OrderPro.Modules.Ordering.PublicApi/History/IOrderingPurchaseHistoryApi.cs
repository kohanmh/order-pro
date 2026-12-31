using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

/// <summary>
/// In-process purchase-history surface for peer modules.
/// Results reuse the same typical-basket and neighbourhood queries as the HTTP endpoints.
/// </summary>
public interface IOrderingPurchaseHistoryApi
{
    Task<Result<IReadOnlyList<OrderingTypicalBasketLine>>> GetTypicalBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int? periodDays,
        CancellationToken cancellationToken = default);

    Task<Result<OrderingNeighbourhoodBasket>> GetNeighbourhoodBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default);
}

public sealed record OrderingTypicalBasketLine(
    Guid ProductId,
    int Quantity,
    int SeenIn,
    int OccasionCount);

public sealed record OrderingNeighbourhoodBasket(
    int IndependentStoreCount,
    double AppliedRadiusKilometers,
    bool SampleSufficient,
    string Source,
    IReadOnlyList<OrderingTypicalBasketLine> Items);
