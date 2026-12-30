namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class DistributorTransferInboxEntry
{
    public Guid EventId { get; set; }
    public DateTime ProcessedAtUtc { get; set; }
}
