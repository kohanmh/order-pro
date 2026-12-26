namespace OrderPro.BuildingBlocks.Application.Idempotency;

public interface IBusinessIdempotencyStore
{
    Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    // Reserve and complete on the same scoped store inside the transaction that saves the business mutation.
    Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null);
}
