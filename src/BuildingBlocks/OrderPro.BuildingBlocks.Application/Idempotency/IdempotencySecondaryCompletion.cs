namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Defaults to the primary completion. Explicit secondary keys can instead retain their own real resource or void evidence.
public sealed class IdempotencySecondaryCompletion
{
    private IdempotencySecondaryCompletion(Guid? resourceId) => ResourceId = resourceId;
    internal Guid? ResourceId { get; }
    public static IdempotencySecondaryCompletion ForResource(Guid resourceId) => resourceId != Guid.Empty
        ? new(resourceId) : throw new ArgumentException("A real resource is required.", nameof(resourceId));
    public static IdempotencySecondaryCompletion WithoutResponse() => new(null);
    internal IdempotencyCompletion CompleteAt(DateTime timestamp) => ResourceId is Guid id
        ? IdempotencyCompletion.ForResource(id, timestamp) : IdempotencyCompletion.WithoutResponse(timestamp);
}
