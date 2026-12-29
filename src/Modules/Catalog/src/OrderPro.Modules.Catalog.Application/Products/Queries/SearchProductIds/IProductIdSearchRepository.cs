using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;

public interface IProductIdSearchRepository : IQueryRepository
{
    Task<IReadOnlyList<Guid>> SearchAsync(string term, string rawTerm, string normalized, string rawNormalized,
        bool includeInactive, CancellationToken cancellationToken);
}
