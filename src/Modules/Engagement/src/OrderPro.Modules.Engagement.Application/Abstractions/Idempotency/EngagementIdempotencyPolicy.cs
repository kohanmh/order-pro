using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

// The historical receipt key was global across all mutations, with the historical
// pipe-delimited digest as its sole consistency check. Preserve that scope and
// equivalence (including legacy trim/culture) when selecting the versioned digest.
internal sealed class EngagementIdempotencyPolicy : IIdempotencyPolicy<EngagementWriteModule>
{
    internal const string Operation = "engagement_mutation";
    internal const string Scope = "global";

    public Error KeyRequired => EngagementErrors.IdempotencyKeyRequired;
    public Error Conflict(string operationName) => EngagementErrors.IdempotencyConflict;
    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(Operation, Scope, key);
}

internal static class EngagementIdempotencyOperations
{
    public static IdempotencyExecution<EngagementWriteModule, Result<Guid>> Mutation(string key, string historicalDigest) =>
        IdempotencyExecution<EngagementWriteModule>.Resource(new IdempotencyOperation<EngagementWriteModule>(
            EngagementIdempotencyPolicy.Operation, key,
            BusinessIdempotencyFingerprint.ComputeVersion2(historicalDigest), [historicalDigest]));
}

internal static class EngagementLedgerFingerprint
{
    public static string HistoricalPayload(string payload) =>
        BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, null, payload);
}
