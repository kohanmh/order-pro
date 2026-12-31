using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

internal sealed class GetAdminPromotionsQueryHandler(IPromotionAdminQueryRepository queries)
    : IQueryHandler<GetAdminPromotionsQuery, PaginatedResult<PromotionAdminResponse>>
{
    public async Task<Result<PaginatedResult<PromotionAdminResponse>>> Handle(
        GetAdminPromotionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<PromotionAdminRow> rows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var items = rows.Select(PromotionAdminMapping.ToResponse).ToList();
        return new PaginatedResult<PromotionAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record PromotionAdminRow(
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
    byte[] RowVersion);

internal static class PromotionAdminMapping
{
    public static PromotionAdminResponse ToResponse(PromotionAdminRow row) =>
        new(
            row.Id,
            row.Code,
            row.ValueKind,
            row.Value,
            row.MinimumAmount,
            row.UsageLimit,
            row.ReservedUses,
            row.CommittedUses,
            row.Budget,
            row.ReservedBudget,
            row.CommittedBudget,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []));
}
