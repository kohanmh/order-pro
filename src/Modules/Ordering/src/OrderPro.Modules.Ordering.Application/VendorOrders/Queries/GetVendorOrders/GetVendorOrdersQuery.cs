using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

public sealed record GetVendorOrdersQuery(
    Guid? OrderId,
    Guid? VendorBranchId,
    string? Status,
    string AccessToken) : IQuery<IReadOnlyList<VendorOrderListItemResponse>>;
