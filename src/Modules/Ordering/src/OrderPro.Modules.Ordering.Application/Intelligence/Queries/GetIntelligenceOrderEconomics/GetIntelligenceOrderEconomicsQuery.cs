using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

public sealed record GetIntelligenceOrderEconomicsQuery(Guid OrderId) : IQuery<IntelligenceOrderEconomicsResponse>;
