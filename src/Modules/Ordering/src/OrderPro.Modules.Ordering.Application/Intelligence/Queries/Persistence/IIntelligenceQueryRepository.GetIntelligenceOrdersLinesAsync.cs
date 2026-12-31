using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

internal partial interface IIntelligenceQueryRepository
{
    Task<IReadOnlyList<GetIntelligenceOrdersQueryHandler.LineRow>> GetIntelligenceOrdersLinesAsync(Guid[] orderIds, CancellationToken cancellationToken);
}
