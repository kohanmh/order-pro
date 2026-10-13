using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

public sealed record IntelOrderCountResponse(Guid CustomerId, int Count);

public sealed record GetIntelOrderCountsQuery(IReadOnlyList<Guid> CustomerIds, int Days)
    : IQuery<IReadOnlyList<IntelOrderCountResponse>>;
