namespace OrderPro.BuildingBlocks.Application.Clock;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
    DateTime Now { get; }
}