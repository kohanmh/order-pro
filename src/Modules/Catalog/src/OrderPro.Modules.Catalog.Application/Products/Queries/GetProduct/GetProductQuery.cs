using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

public sealed record GetProductQuery(
    Guid Id,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    Guid? VendorId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<ProductCardResponse>;
