using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

#pragma warning disable S2326 // Marker selects the owning module's policy.
public interface IIdempotencyPolicy<TModule>
{
    Error KeyRequired { get; }
    Error Conflict(string operationName);
    IdempotencyIdentity CreateIdentity(string operationName, string key);
}
#pragma warning restore S2326
