using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

public sealed record GetVendorOrderQuery(Guid Id, string AccessToken) : IQuery<VendorOrderDetailResponse>;
