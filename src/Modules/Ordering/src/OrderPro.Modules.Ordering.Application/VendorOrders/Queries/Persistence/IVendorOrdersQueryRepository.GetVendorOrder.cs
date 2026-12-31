using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;


namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.Persistence;

internal partial interface IVendorOrdersQueryRepository
{
    Task<(GetVendorOrderQueryHandler.VendorOrderRow? row, IReadOnlyList<GetVendorOrderQueryHandler.LineRow> lines)> GetVendorOrderAsync(Guid id, CancellationToken cancellationToken);
}
