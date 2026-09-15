using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

public sealed record GetAdminPromotionsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<PromotionAdminResponse>>;

public sealed record PromotionAdminResponse(
    Guid Id,
    string Code,
    string ValueKind,
    decimal Value,
    decimal MinimumAmount,
    int UsageLimit,
    int ReservedUses,
    int CommittedUses,
    decimal Budget,
    decimal ReservedBudget,
    decimal CommittedBudget,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsActive,
    string RowVersion);
