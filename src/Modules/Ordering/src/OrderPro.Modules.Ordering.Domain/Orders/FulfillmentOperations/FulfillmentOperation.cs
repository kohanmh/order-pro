using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Ordering.Domain.Orders.FulfillmentOperations;

public sealed class FulfillmentOperation : Entity<Guid>
{
    private FulfillmentOperation()
    {
    }

    private FulfillmentOperation(
        Guid id,
        string idempotencyKey,
        Guid resourceId,
        string resultState,
        string resultVersion,
        DateTime now)
        : base(id)
    {
        IdempotencyKey = idempotencyKey;
        ResourceId = resourceId;
        ResultState = resultState;
        ResultVersion = resultVersion;
        CreatedAtUtc = now;
    }

    public string IdempotencyKey { get; private set; } = null!;
    public Guid ResourceId { get; private set; }
    public string ResultState { get; private set; } = null!;
    public string ResultVersion { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }

    public static FulfillmentOperation Create(
        string idempotencyKey,
        Guid resourceId,
        string resultState,
        string resultVersion,
        DateTime now)
    {
        return new FulfillmentOperation(
            Guid.NewGuid(),
            idempotencyKey.Trim(),
            resourceId,
            resultState,
            resultVersion,
            now);
    }
}
