using OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;

internal sealed class GetIntelligenceOrderQueryHandler(IIntelligenceQueryRepository repository)
    : IQueryHandler<GetIntelligenceOrderQuery, IntelligenceOrderResponse>
{
    public async Task<Result<IntelligenceOrderResponse>> Handle(
        GetIntelligenceOrderQuery request,
        CancellationToken cancellationToken)
    {

        (OrderRow? order, IReadOnlyList<IntelligenceOrderLineResponse> lines) batch = await repository.GetIntelligenceOrderAsync(request.OrderId, cancellationToken);
        OrderRow? order = batch.order;
        if (order is null)
        {
            return Result.Failure<IntelligenceOrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        IReadOnlyList<IntelligenceOrderLineResponse> lines = batch.lines;
        return new IntelligenceOrderResponse(
            order.Id,
            order.UserId,
            order.CustomerId,
            OrderStatusParser.ToWire(order.Status),
            order.SubtotalMinorUnits,
            order.DiscountMinorUnits,
            order.TaxMinorUnits,
            order.TotalMinorUnits,
            order.Currency,
            order.CreatedAtUtc,
            lines);
    }

    internal sealed record OrderRow(
        Guid Id,
        Guid UserId,
        Guid CustomerId,
        int Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
