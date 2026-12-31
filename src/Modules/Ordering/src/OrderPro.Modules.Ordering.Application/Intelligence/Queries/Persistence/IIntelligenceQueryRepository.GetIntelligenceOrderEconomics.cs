using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

internal partial interface IIntelligenceQueryRepository
{
    Task<IntelligenceOrderEconomicsResponse?> GetIntelligenceOrderEconomicsAsync(Guid orderId, CancellationToken cancellationToken);
}
