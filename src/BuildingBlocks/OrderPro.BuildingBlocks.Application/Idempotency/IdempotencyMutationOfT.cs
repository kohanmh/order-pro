using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Only the explicitly typed response is serialized, never a Result wrapper, entity graph, or exception.
public sealed class IdempotencyMutation<TResponse>
{
    private IdempotencyMutation(Result<TResponse> result, DateTime? completedUtc, Guid? resourceId)
    {
        Result = result;
        CompletedUtc = completedUtc;
        ResourceId = resourceId;
    }

    public Result<TResponse> Result { get; }
    internal DateTime? CompletedUtc { get; }
    internal Guid? ResourceId { get; }

    public static IdempotencyMutation<TResponse> Completed(Result<TResponse> result, DateTime completedUtc, Guid? resourceId = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure || resourceId == Guid.Empty)
        {
            throw new InvalidOperationException("Completion requires a successful typed result and optional real resource ID.");
        }
        return new(result, completedUtc, resourceId);
    }

    public static implicit operator IdempotencyMutation<TResponse>(Result<TResponse> result) => new(result, null, null);
}
