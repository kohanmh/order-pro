using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

public sealed record NeighbourhoodBasketResponse(
    int IndependentStoreCount,
    double AppliedRadiusKilometers,
    bool SampleSufficient,
    string Source,
    IReadOnlyList<TypicalBasketLineResponse> Items);
