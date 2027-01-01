using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using Quartz;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply;

[DisallowConcurrentExecution]
internal sealed class ApplyImportJob(
    IEnumerable<IImportEntityApplicator> applicators,
    IImportRecordCommandRepository importRecords,
    IImportBatchCommandRepository importBatches,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOptions<ApplyOptions> applyOptions,
    ILogger<ApplyImportJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ApplyOptions options = applyOptions.Value;
        int batchSize = options.BatchSize <= 0 ? 5000 : options.BatchSize;
        int maxAttempts = options.MaxAttempts <= 0 ? 2 : options.MaxAttempts;
        int retryDelaySeconds = options.RetryDelaySeconds <= 0 ? 60 : options.RetryDelaySeconds;
        DateTime now = dateTimeProvider.UtcNow;

        foreach (IImportEntityApplicator applicator in applicators.OrderBy(x => x.Order).ThenBy(x => x.EntityType))
        {
            IReadOnlyList<ImportRecord> records = await importRecords.GetReadyToApplyAsync(
                applicator.EntityType,
                batchSize,
                now,
                context.CancellationToken);

            if (records.Count == 0)
            {
                continue;
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("DataImport - Applying {Count} {EntityType} staged records (bulk)",records.Count,applicator.EntityType);
            }

            List<ImportRecord> claimed = [];
            foreach (ImportRecord record in records)
            {
                Result claim = record.MarkProcessing();
                if (claim.IsSuccess)
                {
                    claimed.Add(record);
                }
            }

            if (claimed.Count == 0)
            {
                continue;
            }

            Result claimSaved = await unitOfWork.SaveAsync(ImportRecordErrors.ConcurrentUpdate,ImportRecordErrors.ConcurrentUpdate,context.CancellationToken);

            if (claimSaved.IsFailure)
            {
                continue;
            }

            IReadOnlyDictionary<long, ApplyOutcome> outcomes = await applicator.ApplyManyAsync(claimed,context.CancellationToken);

            DateTime appliedAt = dateTimeProvider.UtcNow;
            HashSet<Guid> touchedBatchIds = [];

            foreach (ImportRecord record in claimed)
            {
                ApplyOutcome outcome = outcomes.GetValueOrDefault(record.Id)
                    ?? ApplyOutcome.Fail("Apply outcome missing");
                ImportBatch? batch = await importBatches.GetHeaderAsync(record.BatchId, context.CancellationToken);
                if (batch is not null)
                {
                    touchedBatchIds.Add(batch.Id);
                }

                if (outcome.Succeeded)
                {
                    Result succeeded = record.MarkSucceeded(appliedAt);
                    if (succeeded.IsFailure)
                    {
                        continue;
                    }

                    if (batch is { Status: ImportBatchStatus.Processing })
                    {
                        _ = batch.RecordSucceeded();
                    }

                    continue;
                }

                string error = string.IsNullOrWhiteSpace(outcome.Error)
                    ? "Apply failed"
                    : outcome.Error;

                if (record.Attempts >= maxAttempts)
                {
                    Result failed = record.MarkFailed(
                        $"{error} (permanent after {record.Attempts} attempts)",
                        nextRetryAt: null,
                        appliedAt);
                    if (failed.IsFailure)
                    {
                        continue;
                    }

                    if (batch is { Status: ImportBatchStatus.Processing })
                    {
                        _ = batch.RecordFailed();
                    }
                }
                else
                {
                    Result failed = record.MarkFailed(
                        error,
                        appliedAt.AddSeconds(retryDelaySeconds),
                        appliedAt);
                    if (failed.IsFailure)
                    {
                        continue;
                    }
                }
            }

            Result saved = await unitOfWork.SaveAsync(
                ImportRecordErrors.ConcurrentUpdate,
                ImportRecordErrors.ConcurrentUpdate,
                context.CancellationToken);

            if (saved.IsFailure)
            {
                continue;
            }

            foreach (Guid batchId in touchedBatchIds)
            {
                await TryCompleteBatchAsync(batchId, context.CancellationToken);
            }
        }
    }

    private async Task TryCompleteBatchAsync(Guid batchId, CancellationToken cancellationToken)
    {
        ImportBatch? batch = await importBatches.GetHeaderAsync(batchId, cancellationToken);
        if (batch is null || batch.Status != ImportBatchStatus.Processing)
        {
            return;
        }

        bool hasOpen = await importRecords.HasOpenRecordsAsync(batch.Id, cancellationToken);
        if (hasOpen)
        {
            return;
        }

        Result completed = batch.Complete(dateTimeProvider.UtcNow);
        if (completed.IsFailure)
        {
            return;
        }

        _ = await unitOfWork.SaveAsync(
            ImportBatchErrors.ConcurrentUpdate,
            ImportBatchErrors.ConcurrentUpdate,
            cancellationToken);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "DataImport - Apply completed for import batch {BatchId} ({EntityType})",
                batch.Id,
                batch.EntityType);
        }
    }
}
