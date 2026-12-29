using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IIntelligenceProductQueryRepository : IQueryRepository
{
    Task<IntelligenceProductResponse?> GetIntelligenceProductAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, List<IntelligenceProductResponse> Items)> GetIntelligenceProductsAsync(
        string term, string normalized, int page, int pageSize, CancellationToken cancellationToken);
}
