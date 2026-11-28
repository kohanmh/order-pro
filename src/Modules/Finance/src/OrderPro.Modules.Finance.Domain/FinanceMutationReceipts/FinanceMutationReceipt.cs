namespace OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;

public sealed class FinanceMutationReceipt
{
    private FinanceMutationReceipt()
    {
    }

    public Guid Id { get; private set; }
    public string Operation { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string Fingerprint { get; private set; } = string.Empty;
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static FinanceMutationReceipt Create(
        string operation,
        string idempotencyKey,
        string fingerprint,
        Guid resourceId,
        DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            Operation = operation,
            IdempotencyKey = idempotencyKey,
            Fingerprint = fingerprint,
            ResourceId = resourceId,
            CreatedAtUtc = now
        };
}
