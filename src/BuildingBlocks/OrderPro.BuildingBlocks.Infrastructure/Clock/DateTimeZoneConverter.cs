using OrderPro.BuildingBlocks.Application.Clock;

namespace OrderPro.BuildingBlocks.Infrastructure.Clock;

internal sealed class DateTimeZoneConverter() : IDateTimeZoneConverter
{
    private readonly TimeZoneInfo _timeZone = ResolveIranTimeZone();

    private static TimeZoneInfo ResolveIranTimeZone()
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById("Iran Standard Time", out TimeZoneInfo? windows))
        {
            return windows;
        }

        return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    }

    public DateTime ToLocal(DateTime utcDateTime)
    {
        if (utcDateTime.Kind != DateTimeKind.Utc)
        {
            utcDateTime = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        }
        return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, _timeZone);
    }

    public DateTime ToUtc(DateTime localDateTime)
    {
        if (localDateTime.Kind == DateTimeKind.Utc)
        {
            return localDateTime;
        }
        return TimeZoneInfo.ConvertTimeToUtc(localDateTime, _timeZone);
    }
}