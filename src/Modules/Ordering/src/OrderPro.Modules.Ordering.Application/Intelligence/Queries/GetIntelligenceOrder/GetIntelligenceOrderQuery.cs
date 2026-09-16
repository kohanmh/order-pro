using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;

public sealed record GetIntelligenceOrderQuery(Guid OrderId) : IQuery<IntelligenceOrderResponse>;
