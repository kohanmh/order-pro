using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;


namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

internal partial interface IIntelligenceQueryRepository
{
    Task<(GetIntelligenceOrderQueryHandler.OrderRow? order, IReadOnlyList<IntelligenceOrderLineResponse> lines)> GetIntelligenceOrderAsync(Guid orderId, CancellationToken cancellationToken);
}
