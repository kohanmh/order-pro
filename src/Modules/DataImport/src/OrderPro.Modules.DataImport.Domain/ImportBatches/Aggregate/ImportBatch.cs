using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public sealed class ImportBatch : AggregateRoot<Guid>
{
    private readonly List<ImportRecord> _records = [];

    private ImportBatch()
    {
    }
    private ImportBatch(
        Guid id,
        string sourceCode,
        string entityType,
        string? sourceBatchId,
        DateTime now) : base(id)
    {
        SourceCode = sourceCode;
        EntityType = entityType;
        SourceBatchId = sourceBatchId;
        Status = ImportBatchStatus.Pending;
        StartedAt = now;
        CreatedAt = now;
    }

    public string SourceCode { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string? SourceBatchId { get; private set; }
    public ImportBatchStatus Status { get; private set; }
    public int TotalRecords { get; private set; }
    public int SucceededRecords { get; private set; }
    public int FailedRecords { get; private set; }
    public int SkippedRecords { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public IReadOnlyCollection<ImportRecord> Records => _records.AsReadOnly();

    public static Result<ImportBatch> Create(
        string sourceCode,
        string entityType,
        string? sourceBatchId,
        DateTime now)
    {
        string normalizedSource = (sourceCode ?? string.Empty).Trim();
        if (normalizedSource.Length == 0)
        {
            return Result.Failure<ImportBatch>(ImportBatchErrors.SourceCodeRequired);
        }

        string normalizedEntityType = (entityType ?? string.Empty).Trim();
        if (normalizedEntityType.Length == 0)
        {
            return Result.Failure<ImportBatch>(ImportBatchErrors.EntityTypeRequired);
        }

        var batch = new ImportBatch(
            Guid.NewGuid(),
            normalizedSource,
            normalizedEntityType,
            string.IsNullOrWhiteSpace(sourceBatchId) ? null : sourceBatchId.Trim(),
            now);
        return batch;
    }

    public Result MarkProcessing()
    {
        if (Status is not (ImportBatchStatus.Pending or ImportBatchStatus.Processing))
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        Status = ImportBatchStatus.Processing;
        return Result.Success();
    }

    public Result<ImportRecord> AddRecord(
        string externalId,
        string? sourceVersion,
        string payload,
        DateTime now)
    {
        if (Status is ImportBatchStatus.Completed
            or ImportBatchStatus.CompletedWithErrors
            or ImportBatchStatus.Failed)
        {
            return Result.Failure<ImportRecord>(ImportBatchErrors.InvalidTransition);
        }

        Result<ImportRecord> created = ImportRecord.Create(
            Id,
            SourceCode,
            EntityType,
            externalId,
            sourceVersion,
            payload,
            now);

        if (created.IsFailure)
        {
            return created;
        }

        _records.Add(created.Value);
        TotalRecords++;
        return created.Value;
    }

    public Result RecordSucceeded()
    {
        if (Status != ImportBatchStatus.Processing)
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        SucceededRecords++;
        return Result.Success();
    }

    public Result RecordFailed()
    {
        if (Status != ImportBatchStatus.Processing)
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        FailedRecords++;
        return Result.Success();
    }

    public Result RecordSkipped()
    {
        if (Status != ImportBatchStatus.Processing)
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        SkippedRecords++;
        return Result.Success();
    }

    public Result Complete(DateTime now)
    {
        if (Status != ImportBatchStatus.Processing)
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        Status = FailedRecords > 0
            ? ImportBatchStatus.CompletedWithErrors
            : ImportBatchStatus.Completed;
        CompletedAt = now;
        return Result.Success();
    }

    public Result Fail(DateTime now)
    {
        if (Status is ImportBatchStatus.Completed or ImportBatchStatus.CompletedWithErrors)
        {
            return Result.Failure(ImportBatchErrors.InvalidTransition);
        }

        Status = ImportBatchStatus.Failed;
        CompletedAt = now;
        return Result.Success();
    }
}
