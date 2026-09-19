using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

public sealed record GetAdminCartItemsQuery(Guid? CartId) : IQuery<IReadOnlyList<AdminCartItemResponse>>;
