namespace OrderPro.Modules.Ordering.Domain.Routing;

public sealed class RoutingOperation
{
    private RoutingOperation()
    {
    }

    private RoutingOperation(
        Guid id,
        string operation,
        string key,
        string fingerprint,
        Guid resourceId,
        DateTime now)
    {
        Id = id;
        Operation = operation;
        IdempotencyKey = key;
        RequestFingerprint = fingerprint;
        ResourceId = resourceId;
        CreatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string Operation { get; private set; } = null!;
    public string IdempotencyKey { get; private set; } = null!;
    public string RequestFingerprint { get; private set; } = null!;
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static RoutingOperation Create(
        string operation,
        string key,
        string fingerprint,
        Guid resourceId,
        DateTime now)
    {
        return new RoutingOperation(
            Guid.NewGuid(),
            operation.Trim(),
            key.Trim(),
            fingerprint.Trim(),
            resourceId,
            now);
    }
}
