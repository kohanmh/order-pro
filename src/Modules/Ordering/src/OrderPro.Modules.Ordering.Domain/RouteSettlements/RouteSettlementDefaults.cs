using OrderPro.Modules.Ordering.Domain.RouteStops;

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements;

public static class RouteSettlementDefaults
{
    public static Result<int> Delivered(int loaded, RouteStopStatus stopStatus)
    {
        if (loaded < 0)
        {
            return Result.Failure<int>(SettlementErrors.NegativeQuantities);
        }

        return stopStatus == RouteStopStatus.Delivered ? loaded : 0;
    }
}
