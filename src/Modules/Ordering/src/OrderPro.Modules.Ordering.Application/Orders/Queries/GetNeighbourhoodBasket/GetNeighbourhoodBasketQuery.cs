using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

public sealed record GetNeighbourhoodBasketQuery(
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId) : IQuery<IReadOnlyList<TypicalBasketLineResponse>>;
