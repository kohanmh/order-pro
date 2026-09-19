using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

public sealed record GetIntelligenceOrdersQuery(Guid? CustomerId) : IQuery<IReadOnlyList<IntelligenceOrderResponse>>;
