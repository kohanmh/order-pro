namespace OrderPro.BuildingBlocks.Application.Idempotency;

#pragma warning disable S2326 // The module marker selects a distinct scoped service.
public interface IBusinessIdempotencyStore<TModule>
{
    Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    // Reserve and complete on the same scoped store inside the transaction that saves the business mutation.
    Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null);
}
#pragma warning restore S2326
