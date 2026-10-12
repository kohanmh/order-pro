using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItem;

public sealed record GetAdminOrderItemQuery(Guid OrderItemId) : IQuery<AdminOrderItemResponse>;
