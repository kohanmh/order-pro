using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

internal sealed class GetProductDiscountFactsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductDiscountFactsQuery, ProductDiscountFactsResponse>
{
    public async Task<Result<ProductDiscountFactsResponse>> Handle(
        GetProductDiscountFactsQuery request,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ProductDiscountFactsResponse>> many = await ProductDiscountFactsReader.ReadManyAsync(
            dbConnectionFactory,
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
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductDiscountFactsBatchQuery, IReadOnlyList<ProductDiscountFactsResponse>>
{
    public Task<Result<IReadOnlyList<ProductDiscountFactsResponse>>> Handle(
        GetProductDiscountFactsBatchQuery request,
        CancellationToken cancellationToken) =>
        ProductDiscountFactsReader.ReadManyAsync(
            dbConnectionFactory,
            productAccess,
            request.ProductIds,
            request.UserId,
            cancellationToken);
}
