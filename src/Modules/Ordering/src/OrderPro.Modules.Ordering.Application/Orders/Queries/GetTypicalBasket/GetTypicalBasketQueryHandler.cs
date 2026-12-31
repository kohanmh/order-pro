using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

internal sealed class GetTypicalBasketQueryHandler(IOrdersQueryRepository repository)
    : IQueryHandler<GetTypicalBasketQuery, IReadOnlyList<TypicalBasketLineResponse>>
{
    public async Task<Result<IReadOnlyList<TypicalBasketLineResponse>>> Handle(
        GetTypicalBasketQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLineResponse>>(OrderingErrors.ActorRequired);
        }

        DateTime? sinceUtc = null;
        if (request.PeriodDays is int days && days > 0)
        {
            int clamped = Math.Clamp(days, 1, 3660);
            sinceUtc = DateTime.UtcNow.AddDays(-clamped);
        }

        IReadOnlyList<HistoryRow> history = await repository.GetTypicalBasketAsync(request.ActorUserId, request.CustomerId, request.StoreId, sinceUtc, cancellationToken);

        Result<IReadOnlyList<TypicalBasketLine>> calculated = TypicalBasketCalculator.Calculate(
            history.Select(x => new HistoricalOrderLine(
                x.ProductId,
                x.Quantity,
                DateOnly.FromDateTime(x.CreatedAtUtc))));

        if (calculated.IsFailure)
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLineResponse>>(calculated.Error);
        }

        return calculated.Value
            .Select(x => new TypicalBasketLineResponse(x.ProductId, x.Quantity, x.SeenIn, x.OccasionCount))
            .ToArray();
    }

    internal sealed record HistoryRow(Guid ProductId, int Quantity, DateTime CreatedAtUtc);
}
