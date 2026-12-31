using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

internal partial interface IIntelligenceQueryRepository
{
    Task<IReadOnlyList<GetIntelligenceOrdersQueryHandler.OrderRow>> GetIntelligenceOrdersHeadersAsync(Guid? customerId, string? search, bool hasStatusMatch, int[] statusMatches, CancellationToken cancellationToken);
}
