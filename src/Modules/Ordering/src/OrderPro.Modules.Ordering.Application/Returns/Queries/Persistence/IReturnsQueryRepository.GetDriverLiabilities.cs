using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.Persistence;

internal partial interface IReturnsQueryRepository
{
    Task<IReadOnlyList<GetDriverLiabilitiesQueryHandler.LiabilityRow>> GetDriverLiabilitiesAsync(Guid? driverId, string? status, CancellationToken cancellationToken);
}
