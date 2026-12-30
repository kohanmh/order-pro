using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

#pragma warning disable S2326 // Marker selects the owning module's policy.
public interface IIdempotencyPolicy<TModule>
{
    Error KeyRequired { get; }
    Error Conflict(string operationName);
    IdempotencyIdentity CreateIdentity(string operationName, string key);
    IdempotencyIdentity CreateIdentity(IdempotencyOperation operation) => operation.Context is null
        ? CreateIdentity(operation.Name, operation.Key)
        : throw new InvalidOperationException("Explicit scope context requires an owning module policy.");
}
#pragma warning restore S2326
