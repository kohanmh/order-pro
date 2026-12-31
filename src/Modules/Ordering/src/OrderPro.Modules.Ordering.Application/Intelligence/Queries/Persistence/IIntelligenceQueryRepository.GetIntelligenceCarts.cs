using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

internal partial interface IIntelligenceQueryRepository
{
    Task<IReadOnlyList<IntelligenceCartResponse>> GetIntelligenceCartsAsync(Guid? customerId, string? search, CancellationToken cancellationToken);
}
