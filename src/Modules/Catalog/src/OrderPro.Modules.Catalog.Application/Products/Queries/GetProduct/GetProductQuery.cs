using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

public sealed record GetProductQuery(
    Guid Id,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    Guid? VendorId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? VisitorVendorBranchId = null) : IQuery<GetProductItemResponse>;
