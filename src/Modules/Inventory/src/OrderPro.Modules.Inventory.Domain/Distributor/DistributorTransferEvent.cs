#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorTransferEvent
{
    private DistributorTransferEvent()
    {
    }

    public Guid EventId { get; private set; }
    public Guid BatchId { get; private set; }
    public Guid VendorOrderId { get; private set; }
    public Guid OrderId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }
    public DateTime? ProcessedAtUtc { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime? NextAttemptAtUtc { get; private set; }
    public string? LastError { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
}
