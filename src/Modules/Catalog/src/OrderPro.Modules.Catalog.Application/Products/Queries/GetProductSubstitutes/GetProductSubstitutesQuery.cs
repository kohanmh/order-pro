using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;

public sealed record GetProductSubstitutesQuery(
    Guid Id,
    int Limit,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<IReadOnlyList<ProductCardResponse>>;
