using OrderPro.BuildingBlocks.Application.Clock;

namespace OrderPro.BuildingBlocks.Infrastructure.Clock;

internal sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;

    public DateTime Now => DateTime.Now;
}
