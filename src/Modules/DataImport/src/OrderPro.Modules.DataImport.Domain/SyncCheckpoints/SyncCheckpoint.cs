using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public sealed class SyncCheckpoint : Entity
{
    private SyncCheckpoint()
    {
    }

    public long Id { get; private set; }
    public string SourceCode { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string PublicationBatchId { get; private set; } = string.Empty;
    public string? LastProcessedId { get; private set; }
    public int LastProcessedPage { get; private set; }
    public int BatchSize { get; private set; }
    public long ExtractedRecords { get; private set; }
    public long? TotalRecords { get; private set; }
    public SyncCheckpointStatus Status { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public static Result<SyncCheckpoint> Create(
        string sourceCode,
        string entityType,
        string publicationBatchId,
        int batchSize,
        long? totalRecords,
        DateTime now)
    {
        string normalizedSource = (sourceCode ?? string.Empty).Trim();
        if (normalizedSource.Length == 0)
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.SourceCodeRequired);
        }

        string normalizedEntityType = (entityType ?? string.Empty).Trim();
        if (normalizedEntityType.Length == 0)
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.EntityTypeRequired);
        }

        string normalizedBatchId = (publicationBatchId ?? string.Empty).Trim();
        if (normalizedBatchId.Length == 0)
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.PublicationBatchIdRequired);
        }

        if (batchSize <= 0)
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.BatchSizeInvalid);
        }

        if (totalRecords.HasValue && totalRecords.Value < 0)
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.TotalRecordsInvalid);
        }

        return Result.Success(new SyncCheckpoint
        {
            SourceCode = normalizedSource,
            EntityType = normalizedEntityType,
            PublicationBatchId = normalizedBatchId,
            LastProcessedId = null,
            LastProcessedPage = 0,
            BatchSize = batchSize,
            ExtractedRecords = 0,
            TotalRecords = totalRecords,
            Status = SyncCheckpointStatus.Pending,
            UpdatedAt = now
        });
    }

    public Result MarkProcessing(DateTime now)
    {
        if (Status is SyncCheckpointStatus.Completed)
        {
            return Result.Failure(SyncCheckpointErrors.StatusInvalid);
        }

        Status = SyncCheckpointStatus.Processing;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result AdvancePage(string lastProcessedId, int page, long extractedRecords, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(lastProcessedId))
        {
            return Result.Failure(SyncCheckpointErrors.LastProcessedIdRequired);
        }

        if (page < 0)
        {
            return Result.Failure(SyncCheckpointErrors.LastProcessedPageInvalid);
        }

        if (extractedRecords < 0)
        {
            return Result.Failure(SyncCheckpointErrors.ExtractedRecordsInvalid);
        }

        LastProcessedId = lastProcessedId.Trim();
        LastProcessedPage = page;
        ExtractedRecords = extractedRecords;
        Status = SyncCheckpointStatus.Processing;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Complete(DateTime now)
    {
        Status = SyncCheckpointStatus.Completed;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Fail(DateTime now)
    {
        Status = SyncCheckpointStatus.Failed;
        UpdatedAt = now;
        return Result.Success();
    }
}
