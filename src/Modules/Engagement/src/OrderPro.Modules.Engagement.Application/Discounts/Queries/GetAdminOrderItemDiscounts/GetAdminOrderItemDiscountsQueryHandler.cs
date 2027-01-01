using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

internal sealed class GetAdminOrderItemDiscountsQueryHandler(
    IDiscountLedgerQueryRepository queries,
    IOrderingClient ordering)
    : IQueryHandler<GetAdminOrderItemDiscountsQuery, PaginatedResult<OrderItemGetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<OrderItemGetAdminDiscountsResponse>>> Handle(
        GetAdminOrderItemDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<OrderItemDiscountRow> rows) = await queries.GetLinePageAsync(term, page, pageSize, request.CreatedFromUtc, request.CreatedToUtc, cancellationToken);

        Guid[] orderItemIds = [.. rows.Select(row => row.OrderItemId).Distinct()];
        IReadOnlyDictionary<Guid, OrderItemSnapshot> orderItems = await ordering.GetOrderItemsAsync(
            orderItemIds,
            request.AccessToken,
            cancellationToken);

        var items = rows.Select(row => OrderItemDiscountAdminMapping.Map(row, orderItems)).ToList();
        return new PaginatedResult<OrderItemGetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}

