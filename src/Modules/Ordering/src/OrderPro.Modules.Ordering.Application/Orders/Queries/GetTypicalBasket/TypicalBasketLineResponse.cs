

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

public sealed record TypicalBasketLineResponse(Guid ProductId, int Quantity, int SeenIn, int OccasionCount);
