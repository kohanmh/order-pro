using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public sealed class ImportRecord : Entity
{
    public const int MaxLastErrorLength = 2000;

    private ImportRecord()
    {
    }

    public long Id { get; private set; }
    public Guid BatchId { get; private set; }
    public string SourceCode { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string ExternalId { get; private set; } = string.Empty;
    public string? SourceVersion { get; private set; }
    public string Payload { get; private set; } = string.Empty;
    public ImportRecordStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTime? NextRetryAt { get; private set; }
    public string? LastError { get; private set; }
    public DateTime ReceivedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    internal static Result<ImportRecord> Create(
        Guid batchId,
        string sourceCode,
        string entityType,
        string externalId,
        string? sourceVersion,
        string payload,
        DateTime now)
    {
        if (batchId == Guid.Empty)
        {
            return Result.Failure<ImportRecord>(ImportRecordErrors.BatchIdRequired);
        }

        string normalizedExternalId = (externalId ?? string.Empty).Trim();
        if (normalizedExternalId.Length == 0)
        {
            return Result.Failure<ImportRecord>(ImportRecordErrors.ExternalIdRequired);
        }

        if (string.IsNullOrWhiteSpace(payload))
        {
            return Result.Failure<ImportRecord>(ImportRecordErrors.PayloadRequired);
        }

        return new ImportRecord
        {
            BatchId = batchId,
            SourceCode = sourceCode.Trim(),
            EntityType = entityType.Trim(),
            ExternalId = normalizedExternalId,
            SourceVersion = string.IsNullOrWhiteSpace(sourceVersion) ? null : sourceVersion.Trim(),
            Payload = payload,
            Status = ImportRecordStatus.Pending,
            Attempts = 0,
            ReceivedAt = now
        };
    }

    public Result MarkProcessing()
    {
        // Abandoned claim recovery (job crashed after claim): keep the same attempt.
        if (Status == ImportRecordStatus.Processing)
        {
            NextRetryAt = null;
            return Result.Success();
        }

        if (Status is not (ImportRecordStatus.Pending or ImportRecordStatus.Failed))
        {
            return Result.Failure(ImportRecordErrors.InvalidTransition);
        }

        Status = ImportRecordStatus.Processing;
        Attempts++;
        NextRetryAt = null;
        return Result.Success();
    }

    public Result MarkSucceeded(DateTime now)
    {
        if (Status != ImportRecordStatus.Processing)
        {
            return Result.Failure(ImportRecordErrors.InvalidTransition);
        }

        Status = ImportRecordStatus.Succeeded;
        LastError = null;
        NextRetryAt = null;
        ProcessedAt = now;
        return Result.Success();
    }

    public Result MarkFailed(string? error, DateTime? nextRetryAt, DateTime now)
    {
        if (Status != ImportRecordStatus.Processing)
        {
            return Result.Failure(ImportRecordErrors.InvalidTransition);
        }

        Status = ImportRecordStatus.Failed;
        LastError = TruncateError(error);
        NextRetryAt = nextRetryAt;
        ProcessedAt = now;
        return Result.Success();
    }

    public Result MarkSkipped(string? reason, DateTime now)
    {
        if (Status is not (ImportRecordStatus.Pending or ImportRecordStatus.Processing))
        {
            return Result.Failure(ImportRecordErrors.InvalidTransition);
        }

        Status = ImportRecordStatus.Skipped;
        LastError = TruncateError(reason);
        NextRetryAt = null;
        ProcessedAt = now;
        return Result.Success();
    }

    private static string? TruncateError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return null;
        }

        string trimmed = error.Trim();
        return trimmed.Length <= MaxLastErrorLength
            ? trimmed
            : trimmed[..MaxLastErrorLength];
    }
}
