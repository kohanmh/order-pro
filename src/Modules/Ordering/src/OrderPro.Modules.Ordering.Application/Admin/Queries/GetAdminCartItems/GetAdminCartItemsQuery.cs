using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

public sealed record AdminCartItemResponse(
    Guid Id,
    Guid CartId,
    Guid ProductId,
    Guid VendorProductId,
    Guid VendorId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime PricedAtUtc);

public sealed record GetAdminCartItemsQuery(int Page, int PageSize, Guid? CartId)
    : IQuery<PaginatedResult<AdminCartItemResponse>>;
