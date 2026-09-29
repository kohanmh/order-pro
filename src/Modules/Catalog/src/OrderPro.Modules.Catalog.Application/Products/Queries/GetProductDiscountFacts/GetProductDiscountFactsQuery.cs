using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

public sealed record GetProductDiscountFactsQuery(
    Guid ProductId,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : IQuery<ProductDiscountFactsResponse>;

public sealed record ProductDiscountFactsResponse(
    Guid ProductId,
    string ProductName,
    string ProductSku,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal TaxPercent,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds);
