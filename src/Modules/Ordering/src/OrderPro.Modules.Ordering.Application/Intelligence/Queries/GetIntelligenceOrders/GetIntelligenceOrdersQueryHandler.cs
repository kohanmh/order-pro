using OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

internal sealed class GetIntelligenceOrdersQueryHandler(IIntelligenceQueryRepository repository)
    : IQueryHandler<GetIntelligenceOrdersQuery, IReadOnlyList<IntelligenceOrderResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceOrderResponse>>> Handle(
        GetIntelligenceOrdersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        int[] statusMatches = search is null
            ? []
            : [.. Enum.GetValues<OrderStatus>()
                .Where(status => OrderStatusParser.ToWire(status).Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(status => (int)status)];
        bool hasStatusMatch = statusMatches.Length > 0;

        IReadOnlyList<OrderRow> orders = await repository.GetIntelligenceOrdersHeadersAsync(request.CustomerId, search, hasStatusMatch, statusMatches, cancellationToken);
        if (orders.Count == 0)
        {
            return Array.Empty<IntelligenceOrderResponse>();
        }

        Guid[] orderIds = orders.Select(x => x.Id).ToArray();

        IReadOnlyList<LineRow> lines = await repository.GetIntelligenceOrdersLinesAsync(orderIds, cancellationToken);
        ILookup<Guid, LineRow> grouped = lines.ToLookup(x => x.OrderId);

        return orders.Select(order => new IntelligenceOrderResponse(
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
            grouped[order.Id].Select(line => new IntelligenceOrderLineResponse(
                line.Id,
                line.ProductId,
                line.VendorProductId,
                line.VendorBranchId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.DiscountMinorUnits,
                line.TaxMinorUnits,
                line.Currency)).ToArray())).ToArray();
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

    internal sealed record LineRow(
        Guid Id,
        Guid OrderId,
        Guid ProductId,
        Guid VendorProductId,
        Guid? VendorBranchId,
        int Quantity,
        long UnitPriceMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        string Currency);
}
