using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal sealed class PricingIdempotencyPolicy : IIdempotencyPolicy<PricingWriteModule>
{
    internal const string OperationName = "pricing-mutation";
    private const string Scope = "global";

    public Error KeyRequired => PricingErrors.IdempotencyKeyRequired;
    public Error Conflict(string operationName) => PricingErrors.IdempotencyConflict;
    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(OperationName, Scope, key);
}
