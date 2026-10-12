using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

public sealed record GetAdminDiscountUsagesQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<DiscountUsageAdminResponse>>;

public sealed record DiscountUsageAdminResponse(
    Guid Id,
    Guid? PromotionId,
    Guid? DiscountId,
    Guid OrderId,
    Guid CustomerId,
    decimal Amount,
    string Description,
    Guid? CreatedBy,
    DateTime CreatedAtUtc,
    string? DiscountCode = null,
    string? DiscountName = null);
