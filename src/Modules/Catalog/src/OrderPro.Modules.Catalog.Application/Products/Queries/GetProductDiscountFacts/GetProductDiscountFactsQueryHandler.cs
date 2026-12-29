using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

internal sealed class GetProductDiscountFactsQueryHandler(
    IProductDiscountQueryRepository repository,
    IProductCardQueryRepository productCards,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductDiscountFactsQuery, ProductDiscountFactsResponse>
{
    public async Task<Result<ProductDiscountFactsResponse>> Handle(
        GetProductDiscountFactsQuery request,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ProductDiscountFactsResponse>> many = await ProductDiscountFactsReader.ReadManyAsync(
            repository,
            productCards,
            productAccess,
            [request.ProductId],
            request.UserId,
            cancellationToken);
        return many.IsFailure
            ? Result.Failure<ProductDiscountFactsResponse>(many.Error)
            : many.Value[0];
    }
}

public sealed record GetProductDiscountFactsBatchQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : IQuery<IReadOnlyList<ProductDiscountFactsResponse>>;

internal sealed class GetProductDiscountFactsBatchQueryHandler(
    IProductDiscountQueryRepository repository,
    IProductCardQueryRepository productCards,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductDiscountFactsBatchQuery, IReadOnlyList<ProductDiscountFactsResponse>>
{
    public Task<Result<IReadOnlyList<ProductDiscountFactsResponse>>> Handle(
        GetProductDiscountFactsBatchQuery request,
        CancellationToken cancellationToken) =>
        ProductDiscountFactsReader.ReadManyAsync(
            repository,
            productCards,
            productAccess,
            request.ProductIds,
            request.UserId,
            cancellationToken);
}
