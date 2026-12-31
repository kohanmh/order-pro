using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<IReadOnlyList<GetTypicalBasketQueryHandler.HistoryRow>> GetTypicalBasketAsync(Guid actorUserId, Guid? customerId, Guid? storeId, DateTime? sinceUtc, CancellationToken cancellationToken);
}
