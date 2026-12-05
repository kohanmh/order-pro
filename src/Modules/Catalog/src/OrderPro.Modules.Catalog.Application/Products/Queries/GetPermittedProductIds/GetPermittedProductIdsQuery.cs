using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;

public sealed record GetPermittedProductIdsQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid UserId) : IQuery<IReadOnlyList<Guid>>;

internal sealed class GetPermittedProductIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<GetPermittedProductIdsQuery, IReadOnlyList<Guid>>
{
    public Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPermittedProductIdsQuery request,
        CancellationToken cancellationToken) =>
        ProductDiscountFactsReader.ReadPermittedIdsAsync(
            dbConnectionFactory,
            productAccess,
            request.ProductIds,
            request.UserId,
            cancellationToken);
}
