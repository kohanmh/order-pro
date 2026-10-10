namespace OrderPro.BuildingBlocks.Application.Clock;

public interface IDateTimeZoneConverter
{
    /// <summary>
    /// UTC to Local
    /// </summary>
    DateTime ToLocal(DateTime utcDateTime);

    /// <summary>
    /// Local to UTC
    /// </summary>
    DateTime ToUtc(DateTime localDateTime);
}