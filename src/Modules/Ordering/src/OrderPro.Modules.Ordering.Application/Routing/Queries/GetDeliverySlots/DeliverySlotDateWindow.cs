using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Domain.ValueObjects;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

internal static class DeliverySlotDateWindow
{
    public static Result<(DateTime? From, DateTime? To)> Resolve(
        string? period,
        PersianDate? from,
        PersianDate? to,
        DateTime localNow)
    {
        string key = Normalize(period);
        if (key.Length == 0)
        {
            return (null, null);
        }

        DateTime today = localNow.Date;
        var persianToday = PersianDate.FromDateTime(today);

        return key switch
        {
            "thisyear" => Year(persianToday.Year),
            "lastyear" => Year(persianToday.Year - 1),
            "thismonth" => Month(persianToday.Year, persianToday.Month),
            "lastmonth" => PreviousMonth(persianToday.Year, persianToday.Month),
            "thisweek" => Week(today, 0),
            "lastweek" => Week(today, -7),
            "range" or "rangedate" => Range(from, to),
            _ => Result.Failure<(DateTime? From, DateTime? To)>(RoutingErrors.InvalidDatePeriod)
        };
    }

    private static Result<(DateTime? From, DateTime? To)> Range(PersianDate? from, PersianDate? to)
    {
        if (from is null || to is null)
        {
            return Result.Failure<(DateTime? From, DateTime? To)>(RoutingErrors.RangeRequiresBounds);
        }

        DateTime start = from.Value.ToDateTime().Date;
        DateTime end = to.Value.ToDateTime().Date;
        if (start > end)
        {
            return Result.Failure<(DateTime? From, DateTime? To)>(RoutingErrors.InvalidDateRange);
        }

        return (start, end);
    }

    private static Result<(DateTime? From, DateTime? To)> Year(int year) =>
        Bounds(PersianDate.From(year, 1, 1).ToDateTime().Date, EndOfMonth(year, 12));

    private static Result<(DateTime? From, DateTime? To)> Month(int year, int month) =>
        Bounds(PersianDate.From(year, month, 1).ToDateTime().Date, EndOfMonth(year, month));

    private static Result<(DateTime? From, DateTime? To)> PreviousMonth(int year, int month) =>
        month == 1 ? Month(year - 1, 12) : Month(year, month - 1);

    private static Result<(DateTime? From, DateTime? To)> Week(DateTime today, int offsetDays)
    {
        int sinceSaturday = ((int)today.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
        DateTime start = today.AddDays(-sinceSaturday + offsetDays).Date;
        return Bounds(start, start.AddDays(6));
    }

    private static Result<(DateTime? From, DateTime? To)> Bounds(DateTime start, DateTime end) =>
        (start, end);

    private static DateTime EndOfMonth(int year, int month)
    {
        int day = 31;
        while (!PersianDate.IsValid(year, month, day))
        {
            day--;
        }

        return PersianDate.From(year, month, day).ToDateTime().Date;
    }

    private static string Normalize(string? period)
    {
        if (string.IsNullOrWhiteSpace(period))
        {
            return string.Empty;
        }

        return period.Trim().ToLowerInvariant()
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal);
    }
}
