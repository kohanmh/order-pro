using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

public sealed record GetAdminDiscountsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    DiscountCategory? Category = null,
    Guid? VendorId = null,
    bool? IsActive = null,
    DateTime? ActiveFromUtc = null,
    DateTime? ActiveToUtc = null,
    string? PlanStatus = null,
    string? CustomerCode = null,
    string? SortBy = null,
    string? SortDirection = null) : IQuery<PaginatedResult<GetAdminDiscountsResponse>>;

