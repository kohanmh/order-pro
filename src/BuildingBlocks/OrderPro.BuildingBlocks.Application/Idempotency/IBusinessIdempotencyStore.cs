namespace OrderPro.BuildingBlocks.Application.Idempotency;

#pragma warning disable S2326 // The module marker selects a distinct scoped service.
public interface IBusinessIdempotencyStore<TModule>
{
    Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    // Simple identities only. Implementations must not emulate a set-based batch with per-item SQL.
    Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
        IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
        throw new NotSupportedException("This store does not support set-based inspection.");

    // Reserve and complete on the same scoped store inside the transaction that saves the business mutation.
    Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    // Null slots are SQL-equivalent later occurrences and must be reserved in item order.
    Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
        IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
        throw new NotSupportedException("This store does not support set-based reservation.");

    void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null);

    Guid GetOwningTransactionId() => throw new NotSupportedException("This store does not support idempotent batches.");

    Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken cancellationToken) =>
        throw new NotSupportedException("This store does not support idempotent batches.");

    // Existing Store implementations remain source compatible; versioned completions require explicit support.
    void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion)
    {
        if (completion.ResultVersion != IdempotencyCompletion.LegacyResourceVersion || completion.ResourceId is not Guid resourceId)
        {
            throw new NotSupportedException("This store does not support versioned completion evidence.");
        }
        Complete(reservation, resourceId, completion.CompletedUtc, completion.Payload);
    }
}
#pragma warning restore S2326
