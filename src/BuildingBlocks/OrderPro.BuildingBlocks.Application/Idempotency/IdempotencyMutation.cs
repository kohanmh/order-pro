using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// A successful staged mutation must carry completion evidence. The executor alone completes its reservations.
public sealed class IdempotencyMutation
{
    private IdempotencyMutation(Result result, Guid resourceId, DateTime completedUtc, string? payload)
    {
        Result = result;
        ResourceId = resourceId;
        CompletedUtc = completedUtc;
        Payload = payload;
    }

    public Result Result { get; }
    internal Guid ResourceId { get; }
    internal DateTime CompletedUtc { get; }
    internal string? Payload { get; }

    public static IdempotencyMutation Completed(Result result, Guid resourceId, DateTime completedUtc, string? payload = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure || resourceId == Guid.Empty)
        {
            throw new InvalidOperationException("A completed idempotent mutation requires a successful result and resource ID.");
        }
        return new(result, resourceId, completedUtc, payload);
    }

    // Plain results carry no completion evidence; the executor rejects successful ones.
    public static implicit operator IdempotencyMutation(Result result) => new(result, Guid.Empty, default, null);
}
