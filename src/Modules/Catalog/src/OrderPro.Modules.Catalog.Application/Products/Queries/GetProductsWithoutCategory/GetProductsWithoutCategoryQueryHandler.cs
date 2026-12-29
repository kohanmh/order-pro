using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Maintenance;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

internal sealed class GetProductsWithoutCategoryQueryHandler(IProductLookupQueryRepository repository)
    : IQueryHandler<GetProductsWithoutCategoryQuery, ProductCategoryAuditResponse>
{
    public async Task<Result<ProductCategoryAuditResponse>> Handle(
        GetProductsWithoutCategoryQuery request,
        CancellationToken cancellationToken)
    {

        Guid[] ids = await repository.GetProductsWithoutCategoryAsync(cancellationToken);
        return new ProductCategoryAuditResponse(
            ids.Length,
            ids.Take(100).ToArray(),
            CatalogMaintenanceSnapshot.Compute(ids),
            Applied: false);
    }
}
