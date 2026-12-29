using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakeOrderingPurchaseHistoryApi : IOrderingPurchaseHistoryApi
{
    private readonly Result<IReadOnlyList<OrderingTypicalBasketLine>> _typical;
    private readonly Result<OrderingNeighbourhoodBasket> _neighbourhood;

    public FakeOrderingPurchaseHistoryApi(
        Result<IReadOnlyList<OrderingTypicalBasketLine>>? typical = null,
        Result<OrderingNeighbourhoodBasket>? neighbourhood = null)
    {
        _typical = typical ?? Result.Success<IReadOnlyList<OrderingTypicalBasketLine>>([]);
        _neighbourhood = neighbourhood ?? Result.Success(new OrderingNeighbourhoodBasket(
            0,
            2,
            false,
            "insufficient_geo_sample",
            []));
    }

    public int TypicalCalls { get; private set; }

    public int NeighbourhoodCalls { get; private set; }

    public Task<Result<IReadOnlyList<OrderingTypicalBasketLine>>> GetTypicalBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int? periodDays,
        CancellationToken cancellationToken = default)
    {
        TypicalCalls++;
        return Task.FromResult(_typical);
    }

    public Task<Result<OrderingNeighbourhoodBasket>> GetNeighbourhoodBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        NeighbourhoodCalls++;
        return Task.FromResult(_neighbourhood);
    }
}
