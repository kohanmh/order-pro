

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements;

public sealed record RouteSettlementSplit(int Delivered, int SellableReturn, int DamagedReturn, int Refused)
{
    public int Accounted => checked(Delivered + SellableReturn + DamagedReturn + Refused);

    public static Result<RouteSettlementSplit> Create(
        int loaded,
        int delivered,
        int sellableReturn,
        int damagedReturn,
        int refused)
    {
        if (loaded < 0 || delivered < 0 || sellableReturn < 0 || damagedReturn < 0 || refused < 0)
        {
            return Result.Failure<RouteSettlementSplit>(SettlementErrors.NegativeQuantities);
        }

        var result = new RouteSettlementSplit(delivered, sellableReturn, damagedReturn, refused);
        if (result.Accounted > loaded)
        {
            return Result.Failure<RouteSettlementSplit>(SettlementErrors.ExceedsLoaded);
        }

        return result with { SellableReturn = sellableReturn + loaded - result.Accounted };
    }
}
