using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Idempotency;

// Legacy Engagement prepares tracked edits before its final Save, and the
// discount admin replacement has transactional intermediate flushes. Keep the
// scoped write boundary here while delegating the receipt lifecycle entirely
// to the generic executor. No post-commit side effects execute on replay.
internal sealed class EngagementMutationCommitter(
    EngagementDbContext context,
    IUnitOfWork unitOfWork,
    IBusinessIdempotency<EngagementWriteModule> idempotency) : IEngagementMutationCommitter
{
    public async Task<EngagementMutationCommit> CommitAsync(
        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation,
        Guid resourceId, DateTime timestamp, Error concurrencyError, Error conflictError,
        CancellationToken cancellationToken, Func<CancellationToken, Task<Result>>? apply = null)
    {
        bool committed = false;
        try
        {
            if (resourceId == Guid.Empty)
            {
                return new(Result.Failure<Guid>(CampaignErrors.InvalidReceipt), false);
            }

            await using IEngagementTransaction? transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
            if (transaction is null)
            {
                throw new InvalidOperationException("Engagement idempotent mutations require an owning SQL transaction.");
            }

            bool applied = false;
            Result<Guid> outcome = await idempotency.ExecuteAsync(operation, async (reservation, ct) =>
            {
                if (apply is not null)
                {
                    Result prepared = await apply(ct);
                    if (prepared.IsFailure)
                    {
                        return Result.Failure<Guid>(prepared.Error);
                    }
                }

                reservation.SetCompletionTime(timestamp);
                applied = true;
                return Result.Success(resourceId);
            }, cancellationToken);
            if (!applied || outcome.IsFailure)
            {
                return new(outcome, false);
            }

            Result saved = await unitOfWork.SaveAsync(concurrencyError, conflictError, cancellationToken);
            if (saved.IsFailure)
            {
                return new(Result.Failure<Guid>(saved.Error), false);
            }

            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return new(outcome, true);
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber == 1205)
        {
            return new(Result.Failure<Guid>(concurrencyError), false);
        }
        catch (DbUpdateException exception) when (conflictError == DiscountErrors.CodeAlreadyExists
            && PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber is 207 or 208)
        {
            return new(Result.Failure<Guid>(DiscountErrors.StorageSchemaOutOfDate), false);
        }
        finally
        {
            if (!committed)
            {
                context.ChangeTracker.Clear();
            }
        }
    }
}

// Physical campaign deletion historically released all completed keys attached
// to the deleted resource. This explicitly scoped exception is not a generic
// receipt delete API. The current reservation has no ResourceId until completed.
internal sealed class CampaignReceiptRetirement(EngagementDbContext context, IUnitOfWork unitOfWork) : ICampaignReceiptRetirement
{
    public async Task<Result> RetireAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        if (unitOfWork is not EfUnitOfWork<EngagementDbContext> owner)
        {
            throw new InvalidOperationException("Campaign receipt retirement requires its scoped unit of work.");
        }

        await LegacyResourceReceiptLifecycle.RetireCompletedAsync(context, owner,
            EngagementIdempotencyPolicy.Operation, EngagementIdempotencyPolicy.Scope, campaignId, cancellationToken);
        return Result.Success();
    }
}
