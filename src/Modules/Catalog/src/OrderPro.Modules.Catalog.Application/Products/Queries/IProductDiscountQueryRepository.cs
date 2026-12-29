using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts.ProductDiscountFactsReader;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IProductDiscountQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ProductFactsRow>> LoadDiscountProductsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryLinkRow>> LoadProductCategoriesAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaxCategoryNode>> LoadTaxCategoriesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TaxRateCandidate>> LoadActiveTaxRatesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<MethodRow>> LoadMethodRestrictionsAsync(Guid[] allCategoryIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> LoadPermittedCandidatesAsync(Guid[] ids, CancellationToken cancellationToken);
}
