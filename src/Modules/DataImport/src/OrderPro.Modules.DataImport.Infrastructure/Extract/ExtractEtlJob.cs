using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;
using Quartz;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

[DisallowConcurrentExecution]
internal sealed class ExtractEtlJob(
    EtlPublicationBatchReader publicationReader,
    IEnumerable<IEtlTableReader> tableReaders,
    IImportBatchCommandRepository importBatches,
    ISyncCheckpointCommandRepository syncCheckpoints,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOptions<ExtractOptions> extractOptions,
    ILogger<ExtractEtlJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("DataImport - Beginning ETL extract");

        int batchSize = extractOptions.Value.BatchSize <= 0 ? 5000 : extractOptions.Value.BatchSize;

        foreach (IEtlTableReader reader in tableReaders)
        {
            await ExtractPendingPublicationBatchesAsync(reader, batchSize, context.CancellationToken);
        }

        logger.LogInformation("DataImport - Completed ETL extract");
    }

    private async Task ExtractPendingPublicationBatchesAsync(
        IEtlTableReader reader,
        int batchSize,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<EtlPublicationBatch> publicationBatches =
            await publicationReader.GetCompletedAsync(reader.EntityType, cancellationToken);

        int processed = 0;

        foreach (EtlPublicationBatch publicationBatch in publicationBatches)
        {
            string sourceBatchId = publicationBatch.Guid.ToString();

            ImportBatch? existingBatch = await importBatches.GetBySourceBatchAsync(
                ExtractSourceCodes.OrderProDbEtl,
                reader.EntityType,
                sourceBatchId,
                cancellationToken);

            if (existingBatch is { Status: ImportBatchStatus.Completed or ImportBatchStatus.CompletedWithErrors })
            {
                continue;
            }

            SyncCheckpoint? existingCheckpoint = await syncCheckpoints.GetByPublicationAsync(
                ExtractSourceCodes.OrderProDbEtl,
                reader.EntityType,
                sourceBatchId,
                cancellationToken);

            // Empty extract left ImportBatch Processing + checkpoint Completed — close it and move on.
            if (existingCheckpoint is { Status: SyncCheckpointStatus.Completed })
            {
                if (existingBatch is { Status: ImportBatchStatus.Processing, TotalRecords: 0 })
                {
                    Result closed = existingBatch.Complete(dateTimeProvider.UtcNow);
                    if (closed.IsSuccess)
                    {
                        _ = await unitOfWork.SaveAsync(
                            ImportBatchErrors.ConcurrentUpdate,
                            ImportBatchErrors.AlreadyExists,
                            cancellationToken);
                    }
                }

                continue;
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "DataImport - Extracting {EntityType} publication batch {PublicationBatchId}",
                    reader.EntityType,
                    sourceBatchId);
            }

            Result extracted = await ExtractPublicationBatchAsync(
                reader,
                publicationBatch.Guid,
                sourceBatchId,
                existingBatch,
                existingCheckpoint,
                batchSize,
                cancellationToken);

            if (extracted.IsFailure)
            {
                logger.LogWarning(
                    "DataImport - Extract paused for {EntityType} publication batch {PublicationBatchId}: {Error}",
                    reader.EntityType,
                    sourceBatchId,
                    extracted.Error.Description);
                return;
            }

            processed++;
        }

        if (processed == 0 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("DataImport - No pending publication batches for {EntityType}", reader.EntityType);
        }
        else if (processed > 0 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "DataImport - Extracted {ProcessedCount} publication batch(es) for {EntityType}",
                processed,
                reader.EntityType);
        }
    }

    private async Task<Result> ExtractPublicationBatchAsync(
        IEtlTableReader reader,
        Guid publicationBatchGuid,
        string sourceBatchId,
        ImportBatch? existingBatch,
        SyncCheckpoint? existingCheckpoint,
        int batchSize,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;

        ImportBatch batch = existingBatch ?? CreateBatch(reader.EntityType, sourceBatchId, now);
        if (existingBatch is null)
        {
            importBatches.Add(batch);
        }

        SyncCheckpoint checkpoint = existingCheckpoint ?? CreateCheckpoint(reader.EntityType, sourceBatchId, batchSize, now);
        if (existingCheckpoint is null)
        {
            syncCheckpoints.Add(checkpoint);
        }

        Result processing = batch.MarkProcessing();
        if (processing.IsFailure)
        {
            return processing;
        }

        Result checkpointProcessing = checkpoint.MarkProcessing(now);
        if (checkpointProcessing.IsFailure)
        {
            return checkpointProcessing;
        }

        Result claimed = await unitOfWork.SaveAsync(
            ImportBatchErrors.ConcurrentUpdate,
            ImportBatchErrors.AlreadyExists,
            cancellationToken);

        if (claimed.IsFailure)
        {
            return claimed;
        }

        string? lastProcessedId = checkpoint.LastProcessedId;
        long extractedRecords = checkpoint.ExtractedRecords;
        int page = checkpoint.LastProcessedPage;

        while (true)
        {
            IReadOnlyList<EtlExtractedRow> rows = await reader.ReadPageAsync(
                publicationBatchGuid,
                lastProcessedId,
                batchSize,
                cancellationToken);

            if (rows.Count == 0)
            {
                break;
            }

            now = dateTimeProvider.UtcNow;

            foreach (EtlExtractedRow row in rows)
            {
                Result<ImportRecord> added = batch.AddRecord(row.ExternalId, row.SourceVersion, row.Payload, now);

                if (added.IsFailure)
                {
                    return added;
                }
            }

            lastProcessedId = rows[^1].ExternalId;
            extractedRecords += rows.Count;
            page++;

            Result advanced = checkpoint.AdvancePage(lastProcessedId, page, extractedRecords, now);
            if (advanced.IsFailure)
            {
                return advanced;
            }

            Result savedPage = await unitOfWork.SaveAsync(
                SyncCheckpointErrors.ConcurrentUpdate,
                ImportBatchErrors.AlreadyExists,
                cancellationToken);

            if (savedPage.IsFailure)
            {
                return savedPage;
            }

            // Records and checkpoint have committed together. Reload only the headers so
            // subsequent pages do not repeatedly detect changes over all prior rows.
            Guid batchId = batch.Id;
            long checkpointId = checkpoint.Id;
            unitOfWork.ReleaseCommittedTracking();
            batch = await importBatches.GetHeaderAsync(batchId, cancellationToken)
                ?? throw new InvalidOperationException("The committed import batch no longer exists.");
            checkpoint = await syncCheckpoints.GetByIdAsync(checkpointId, cancellationToken)
                ?? throw new InvalidOperationException("The committed sync checkpoint no longer exists.");

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "DataImport - Saved page {Page} for {EntityType} ({ExtractedRecords} records)",
                    page,
                    reader.EntityType,
                    extractedRecords);
            }
        }

        now = dateTimeProvider.UtcNow;

        Result completedCheckpoint = checkpoint.Complete(now);
        if (completedCheckpoint.IsFailure)
        {
            return completedCheckpoint;
        }

        if (extractedRecords == 0)
        {
            // No rows for this publication group — nothing to apply; close the import batch.
            Result completedEmptyBatch = batch.Complete(now);
            if (completedEmptyBatch.IsFailure)
            {
                return completedEmptyBatch;
            }

            Result savedEmpty = await unitOfWork.SaveAsync(
                SyncCheckpointErrors.ConcurrentUpdate,
                ImportBatchErrors.AlreadyExists,
                cancellationToken);

            if (savedEmpty.IsSuccess && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "DataImport - Empty publication batch {PublicationBatchId} for {EntityType}; import batch completed with 0 records",
                    sourceBatchId,
                    reader.EntityType);
            }

            return savedEmpty;
        }

        // Staging has rows; ImportBatch stays Processing until Apply finishes.
        Result saved = await unitOfWork.SaveAsync(
            SyncCheckpointErrors.ConcurrentUpdate,
            ImportBatchErrors.AlreadyExists,
            cancellationToken);

        if (saved.IsSuccess && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "DataImport - Staging completed for {EntityType} publication batch {PublicationBatchId} ({ExtractedRecords} records); waiting for apply",
                reader.EntityType,
                sourceBatchId,
                extractedRecords);
        }

        return saved;
    }

    private static ImportBatch CreateBatch(string entityType, string sourceBatchId, DateTime now)
    {
        Result<ImportBatch> created = ImportBatch.Create(
            ExtractSourceCodes.OrderProDbEtl,
            entityType,
            sourceBatchId,
            now);

        return created.IsSuccess ? created.Value : throw new InvalidOperationException(created.Error.Description);
    }

    private static SyncCheckpoint CreateCheckpoint(string entityType, string publicationBatchId, int batchSize, DateTime now)
    {
        Result<SyncCheckpoint> created = SyncCheckpoint.Create(
            ExtractSourceCodes.OrderProDbEtl,
            entityType,
            publicationBatchId,
            batchSize,
            totalRecords: null,
            now);

        return created.IsSuccess ? created.Value : throw new InvalidOperationException(created.Error.Description);
    }
}
