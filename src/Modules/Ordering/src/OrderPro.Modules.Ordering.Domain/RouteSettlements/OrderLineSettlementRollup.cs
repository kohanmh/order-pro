

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements;

public sealed record OrderLineSettlementTotals(int Delivered, int Fulfilled, int Damaged, int Backordered);

public static class OrderLineSettlementRollup
{
    public static Result<OrderLineSettlementTotals> Calculate(
        int ordered,
        IEnumerable<(int Delivered, int Damaged)> outcomes)
    {
        if (ordered < 0)
        {
            return Result.Failure<OrderLineSettlementTotals>(SettlementErrors.NegativeQuantities);
        }

        (int Delivered, int Damaged)[] rows = outcomes.ToArray();
        if (rows.Any(x => x.Delivered < 0 || x.Damaged < 0 || x.Damaged > x.Delivered))
        {
            return Result.Failure<OrderLineSettlementTotals>(SettlementErrors.InvalidLineOutcome);
        }

        int delivered = Math.Min(ordered, rows.Sum(x => x.Delivered));
        int damaged = Math.Min(delivered, rows.Sum(x => x.Damaged));
        return new OrderLineSettlementTotals(delivered, delivered - damaged, damaged, ordered - delivered);
    }
}
