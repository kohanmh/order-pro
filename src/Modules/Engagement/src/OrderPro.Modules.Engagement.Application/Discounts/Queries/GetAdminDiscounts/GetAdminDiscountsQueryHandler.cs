using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(
    IDiscountAdminQueryRepository queries)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<GetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<GetAdminDiscountsResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<GetAdminDiscountsDataRow> rows) = await queries.GetPageAsync(
            term, request.Category?.ToString(), request.IsActive, request.ActiveFromUtc, request.ActiveToUtc, request.VendorId,
            page, pageSize, cancellationToken);
        var items = rows
            .Select(DiscountAdminMapping.ToResponse)
            .ToList();
        return new PaginatedResult<GetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}

