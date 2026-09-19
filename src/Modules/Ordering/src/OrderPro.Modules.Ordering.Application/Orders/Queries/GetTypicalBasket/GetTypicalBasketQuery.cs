using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

public sealed record GetTypicalBasketQuery(Guid ActorUserId, Guid? CustomerId, Guid? StoreId)
    : IQuery<IReadOnlyList<TypicalBasketLineResponse>>;
