using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<ProductSubstitutionResponse> rows)> GetAdminSubstitutionsAsync(string? search, bool hasProductMatch, Guid[] matchedProductIds, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken);
}
