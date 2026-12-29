using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Infrastructure.Database.Commands;

internal sealed class CatalogMutationIdempotency(ModuleIdempotencyStore<CatalogDbContext> store) : ICatalogMutationIdempotency
{
    public Task<BusinessIdempotencyResult> InspectAsync(
        IdempotencyIdentity identity, string fingerprint, CancellationToken cancellationToken) =>
        store.InspectAsync(new BusinessIdempotencyRequest(identity, fingerprint), cancellationToken);

    public void StageCompleted(string key, string fingerprint, Guid resourceId, DateTime timestamp) =>
        store.StageCompleted(Guid.NewGuid(), IdempotencyGuard.Identity(key), fingerprint, resourceId, timestamp);
}
