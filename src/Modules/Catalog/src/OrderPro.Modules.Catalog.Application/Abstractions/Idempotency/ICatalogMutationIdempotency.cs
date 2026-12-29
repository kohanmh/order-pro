using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal interface ICatalogMutationIdempotency
{
    Task<BusinessIdempotencyResult> InspectAsync(
        IdempotencyIdentity identity, string fingerprint, CancellationToken cancellationToken);

    void StageCompleted(string key, string fingerprint, Guid resourceId, DateTime timestamp);
}
