using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;

public sealed record GetAdminOrderItemsQuery(Guid? OrderId) : IQuery<IReadOnlyList<AdminOrderItemResponse>>;
