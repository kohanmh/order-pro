using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorTransferEvent : Entity<Guid>
{
    private DistributorTransferEvent()
    {
    }

    public Guid EventId => Id;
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

    public void MarkProcessed(DateTime now)
    {
        ProcessedAtUtc = now;
        AttemptCount++;
        LastError = null;
    }

    public void RecordFailure(DateTime now, string error)
    {
        AttemptCount++;
        NextAttemptAtUtc = now.AddSeconds(30);
        LastError = error.Length > 1000 ? error[..1000] : error;
    }
}
