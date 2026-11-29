using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItem;

public sealed record GetAdminOrderItemQuery(Guid OrderItemId) : IQuery<AdminOrderItemResponse>;
