using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

public sealed record GetAdminDiscountUsagesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string AccessToken = "",
    DateTime? CreatedFromUtc = null,
    DateTime? CreatedToUtc = null)
    : IQuery<PaginatedResult<DiscountUsageAdminResponse>>;

public sealed record DiscountUsageDiscountRef(Guid Id, string Name, string Code);

public sealed record DiscountUsageCustomerRef(Guid Id, string Name);

public sealed record DiscountUsagePromotionRef(Guid Id, string Code);

public sealed record DiscountUsageAdminResponse(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    DateTime CreatedAtUtc,
    DiscountUsageDiscountRef? Discount,
    DiscountUsageCustomerRef Customer,
    DiscountUsagePromotionRef? Promotion);
