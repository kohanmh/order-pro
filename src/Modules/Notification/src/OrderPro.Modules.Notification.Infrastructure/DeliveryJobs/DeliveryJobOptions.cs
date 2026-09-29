namespace OrderPro.Modules.Notification.Infrastructure.DeliveryJobs;

internal sealed class DeliveryJobOptions
{
    public const string SectionName = "Notification:Delivery";

    public int IntervalInSeconds { get; init; } = 15;
    public int BatchSize { get; init; } = 20;
}
