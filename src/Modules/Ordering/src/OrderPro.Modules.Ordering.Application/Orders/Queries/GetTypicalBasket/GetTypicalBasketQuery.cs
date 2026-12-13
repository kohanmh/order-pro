namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

public sealed record GetTypicalBasketQuery(
    Guid ActorUserId,
    Guid? CustomerId,
    Guid? StoreId,
    /// <summary>Optional lookback window in days (1–3660). Null = full history.</summary>
    int? PeriodDays = null) : IQuery<IReadOnlyList<TypicalBasketLineResponse>>;
