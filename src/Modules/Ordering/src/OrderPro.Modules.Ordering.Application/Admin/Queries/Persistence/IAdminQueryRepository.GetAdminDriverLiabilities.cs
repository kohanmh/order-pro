using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<GetAdminDriverLiabilitiesQueryHandler.Row>> GetAdminDriverLiabilitiesAsync(string? search, bool hasStatusMatch, bool hasReasonMatch, string[] matchedStatuses, string[] matchedReasons, CancellationToken cancellationToken);
}
