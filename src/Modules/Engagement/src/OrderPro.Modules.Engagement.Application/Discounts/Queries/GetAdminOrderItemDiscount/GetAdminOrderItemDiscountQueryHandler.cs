using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscount;

internal sealed class GetAdminOrderItemDiscountQueryHandler(
    IDiscountLedgerQueryRepository queries,
    IOrderingClient ordering)
    : IQueryHandler<GetAdminOrderItemDiscountQuery, OrderItemGetAdminDiscountsResponse>
{
    public async Task<Result<OrderItemGetAdminDiscountsResponse>> Handle(
        GetAdminOrderItemDiscountQuery request,
        CancellationToken cancellationToken)
    {
        OrderItemDiscountRow? row = await queries.GetLineAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<OrderItemGetAdminDiscountsResponse>(DiscountErrors.NotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, OrderItemSnapshot> orderItems = await ordering.GetOrderItemsAsync(
            [row.OrderItemId],
            request.AccessToken,
            cancellationToken);

        return OrderItemDiscountAdminMapping.Map(row, orderItems);
    }
}

