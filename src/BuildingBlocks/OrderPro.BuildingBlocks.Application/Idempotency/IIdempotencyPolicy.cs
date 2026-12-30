using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public interface IIdempotencyPolicy<TModule>
{
    Error KeyRequired { get; }
    Error Conflict(string operationName);
    IdempotencyIdentity CreateIdentity(string operationName, string key);
    IdempotencyIdentity CreateIdentity(IdempotencyOperation<TModule> operation) => operation.Context is null
        ? CreateIdentity(operation.Name, operation.Key)
        : throw new InvalidOperationException("Explicit scope context requires an owning module policy.");
}
