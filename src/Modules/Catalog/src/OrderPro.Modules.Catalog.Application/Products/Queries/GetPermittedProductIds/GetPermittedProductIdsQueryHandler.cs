using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;

internal sealed class GetPermittedProductIdsQueryHandler(
    IProductDiscountQueryRepository repository,
    IProductCardQueryRepository productCards,
    IUserProductAccess productAccess)
    : IQueryHandler<GetPermittedProductIdsQuery, IReadOnlyList<Guid>>
{
    public Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPermittedProductIdsQuery request,
        CancellationToken cancellationToken) =>
        ProductDiscountFactsReader.ReadPermittedIdsAsync(
            repository,
            productCards,
            productAccess,
            request.ProductIds,
            request.UserId,
            cancellationToken);
}
