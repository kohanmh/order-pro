using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal sealed class CatalogIdempotencyPolicy : IIdempotencyPolicy<CatalogWriteModule>
{
    internal const string OperationName = "catalog-mutation";
    private const string Scope = "global";

    public Error KeyRequired => CatalogErrors.IdempotencyKeyRequired;

    public Error Conflict(string operationName) => CatalogErrors.IdempotencyConflict;

    public IdempotencyIdentity CreateIdentity(string operationName, string key) =>
        new(OperationName, Scope, key);
}
