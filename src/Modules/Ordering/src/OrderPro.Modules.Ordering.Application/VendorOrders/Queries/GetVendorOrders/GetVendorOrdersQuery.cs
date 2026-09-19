using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

public sealed record GetVendorOrdersQuery(Guid? OrderId, Guid? VendorBranchId, string? Status)
    : IQuery<IReadOnlyList<VendorOrderResponse>>;
