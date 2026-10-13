using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

public sealed record IntelOrderStatResponse(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);

public sealed record GetIntelOrderStatsQuery(int Days = 365) : IQuery<IReadOnlyList<IntelOrderStatResponse>>;
