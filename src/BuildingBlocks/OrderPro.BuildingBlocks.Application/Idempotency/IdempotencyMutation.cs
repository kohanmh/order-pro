using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// A successful staged mutation must carry explicit completion evidence. The executor alone completes reservations.
public sealed class IdempotencyMutation
{
    private IdempotencyMutation(Result result, IdempotencyCompletion? completion)
    {
        Result = result;
        Completion = completion;
    }

    public Result Result { get; }
    internal IdempotencyCompletion? Completion { get; }

    public static IdempotencyMutation Completed(Result result, Guid resourceId, DateTime completedUtc, string? payload = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("A completed idempotent mutation requires a successful result.");
        }
        return new(result, IdempotencyCompletion.ForResource(resourceId, completedUtc, payload));
    }

    public static IdempotencyMutation CompletedWithoutResponse(Result result, DateTime completedUtc)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("A completed idempotent mutation requires a successful result.");
        }
        return new(result, IdempotencyCompletion.WithoutResponse(completedUtc));
    }

    // Plain results carry no completion evidence; the executor rejects successful ones.
    public static implicit operator IdempotencyMutation(Result result) => new(result, null);
}
