using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

public sealed record GetAdminReturnsQuery(string? Status, Guid? OrderId, int? Limit)
    : IQuery<IReadOnlyList<AdminReturnListItemResponse>>;
