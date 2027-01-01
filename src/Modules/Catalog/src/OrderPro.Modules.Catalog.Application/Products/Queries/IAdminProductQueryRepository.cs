using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IAdminProductQueryRepository : IQueryRepository
{
    Task<(int TotalCount, IReadOnlyList<ProductAdminRow> Items)> GetAdminProductsAsync(
        GetAdminProductsQuery request, string term, string normalized, string? unit,
        string sortKey, bool sortDescending, int page, int pageSize, IReadOnlyList<Guid> vendorProductIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductExportResponse>> ExportAdminProductsAsync(
        ExportAdminProductsQuery request, string term, string? unit, IReadOnlyList<Guid> vendorProductIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<GetAdminProductSelectionQueryHandler.SelectionRow>> GetAdminProductSelectionAsync(
        GetAdminProductSelectionQuery request, string term, string? unit, IReadOnlyList<Guid> vendorProductIds, CancellationToken cancellationToken);

    Task<GetAdminProductQueryHandler.DetailRow?> LoadAdminProductAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<GetAdminProductQueryHandler.CategoryChainRow>> LoadAdminProductCategoriesAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<GetAdminProductQueryHandler.AudienceRow>> LoadAdminProductAudienceAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductImageCardResponse>> LoadAdminProductImagesAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaxCategoryNode>> LoadTaxCategoryChainAsync(Guid[] ids, int maxDepth, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaxRateCandidate>> LoadAdminTaxRatesAsync(CancellationToken cancellationToken);
}
