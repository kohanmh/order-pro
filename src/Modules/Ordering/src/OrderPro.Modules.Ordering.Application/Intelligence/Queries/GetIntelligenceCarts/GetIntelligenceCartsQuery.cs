using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

public sealed record GetIntelligenceCartsQuery(Guid? CustomerId, string SearchTerm = "")
    : IQuery<IReadOnlyList<IntelligenceCartResponse>>;
