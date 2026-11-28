using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

public sealed record GetProductDiscountFactsQuery(
    Guid ProductId,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : IQuery<ProductDiscountFactsResponse>;
