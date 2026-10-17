using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;

public sealed record GetAdminOrderItemsByIdsQuery(IReadOnlyList<Guid> Ids)
    : IQuery<IReadOnlyList<AdminOrderItemResponse>>;
