using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;
using OrderPro.Modules.Ordering.PublicApi.Intelligence;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingIntelligenceApi))]
internal sealed class OrderingIntelligenceApi(ISender sender, IOrderingCaller caller) : IOrderingIntelligenceApi
{
    public Task<Result<IReadOnlyList<OrderingIntelligenceOrder>>> ListOrdersAsync(Guid? customerId, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<IntelligenceOrderResponse>, IReadOnlyList<OrderingIntelligenceOrder>>(new GetIntelligenceOrdersQuery(customerId, string.Empty), items => items.Select(MapOrder).ToArray(), cancellationToken);

    public Task<Result<OrderingIntelligenceOrder>> GetOrderAsync(Guid id, CancellationToken cancellationToken) =>
        ReadAsync(new GetIntelligenceOrderQuery(id), MapOrder, cancellationToken);

    public Task<Result<OrderingIntelligenceEconomics>> GetOrderEconomicsAsync(Guid id, CancellationToken cancellationToken) =>
        ReadAsync(new GetIntelligenceOrderEconomicsQuery(id), item => new OrderingIntelligenceEconomics(item.OrderId, item.GrossMinorUnits, item.DiscountMinorUnits, item.TaxMinorUnits, item.NetMinorUnits, item.Currency), cancellationToken);

    public Task<Result<IReadOnlyList<OrderingIntelligenceCart>>> ListCartsAsync(Guid? customerId, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<IntelligenceCartResponse>, IReadOnlyList<OrderingIntelligenceCart>>(new GetIntelligenceCartsQuery(customerId, string.Empty), items => items.Select(item => new OrderingIntelligenceCart(item.Id, item.UserId, item.CustomerId, item.StoreId, item.ItemCount, item.UpdatedAtUtc)).ToArray(), cancellationToken);

    public Task<Result<IReadOnlyList<OrderingIntelligenceStat>>> ListStatsAsync(int days, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<IntelOrderStatResponse>, IReadOnlyList<OrderingIntelligenceStat>>(new GetIntelOrderStatsQuery(days), items => items.Select(item => new OrderingIntelligenceStat(item.CustomerId, item.UserId, item.Frequency, item.MonetaryMinorUnits, item.LastOrderAtUtc)).ToArray(), cancellationToken);

    public Task<Result<IReadOnlyList<OrderingIntelligenceCount>>> CountOrdersAsync(IReadOnlyList<Guid> customerIds, int days, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<IntelOrderCountResponse>, IReadOnlyList<OrderingIntelligenceCount>>(new GetIntelOrderCountsQuery(customerIds, days), items => items.Select(item => new OrderingIntelligenceCount(item.CustomerId, item.Count)).ToArray(), cancellationToken);

    private async Task<Result<TOutput>> ReadAsync<TInput, TOutput>(
        IRequest<Result<TInput>> query, Func<TInput, TOutput> map, CancellationToken cancellationToken)
    {
        if (!caller.CanReadOrders)
        {
            return Result.Failure<TOutput>(Error.Forbidden("Ordering.Intelligence.Forbidden", "Order read permission is required."));
        }

        Result<TInput> result = await sender.Send(query, cancellationToken);
        return result.IsFailure ? Result.Failure<TOutput>(result.Error) : Result.Success(map(result.Value));
    }

    private static OrderingIntelligenceOrder MapOrder(IntelligenceOrderResponse item) => new(
        item.Id, item.CustomerId, item.Status, item.SubtotalMinorUnits, item.DiscountMinorUnits,
        item.TaxMinorUnits, item.TotalMinorUnits, item.Currency, item.CreatedAtUtc);
}
