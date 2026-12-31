using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<(OrderRow? Header, IReadOnlyList<OrderLineRow> Lines, GetOrderQueryHandler.VendorNamesRow? Vendor, IReadOnlyList<GetOrderQueryHandler.StatusLogRow> Logs)> GetOrderAsync(GetOrderQuery request, CancellationToken cancellationToken);
}
