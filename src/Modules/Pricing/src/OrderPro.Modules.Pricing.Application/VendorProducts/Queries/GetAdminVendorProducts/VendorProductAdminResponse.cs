using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record GetAdminVendorProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<VendorProductAdminResponse>>;

public sealed record VendorProductAdminResponse(
    Guid Id,
    Guid VendorBranchId,
    Guid ProductId,
    string? VendorSku,
    int MinimumQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);
