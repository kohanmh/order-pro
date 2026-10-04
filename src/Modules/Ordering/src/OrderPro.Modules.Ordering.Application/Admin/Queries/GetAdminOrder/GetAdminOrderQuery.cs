using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrder;

public sealed record GetAdminOrderQuery(Guid OrderId, string AccessToken) : IQuery<AdminOrderDetailResponse>;
