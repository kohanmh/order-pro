using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

// Transaction owner for pre-existing staged aggregate edits. Receipt reserve,
// replay, conflict, evidence validation and completion belong to BuildingBlocks.
internal interface IEngagementMutationCommitter
{
    Task<EngagementMutationCommit> CommitAsync(
        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation,
        Guid resourceId, DateTime timestamp, Error concurrencyError, Error conflictError,
        CancellationToken cancellationToken, Func<CancellationToken, Task<Result>>? apply = null);
}

internal sealed record EngagementMutationCommit(Result<Guid> Result, bool Applied);

internal interface ICampaignReceiptRetirement
{
    Task<Result> RetireAsync(Guid campaignId, CancellationToken cancellationToken);
}
