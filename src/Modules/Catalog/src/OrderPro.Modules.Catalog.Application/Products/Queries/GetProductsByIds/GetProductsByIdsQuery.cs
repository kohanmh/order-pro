using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

public sealed record GetProductsByIdsQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid[]? VendorIds = null) : IQuery<IReadOnlyList<GetProductsByIdsResponse>>;
