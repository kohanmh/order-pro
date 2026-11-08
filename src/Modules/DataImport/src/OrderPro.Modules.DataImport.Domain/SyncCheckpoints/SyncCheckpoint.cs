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
    public string CheckpointJson { get; private set; } = string.Empty;
    public DateTime? LastSuccessfulSyncAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public static Result<SyncCheckpoint> Create(
        string sourceCode,
        string entityType,
        string checkpointJson,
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

        if (string.IsNullOrWhiteSpace(checkpointJson))
        {
            return Result.Failure<SyncCheckpoint>(SyncCheckpointErrors.CheckpointRequired);
        }

        return new SyncCheckpoint
        {
            SourceCode = normalizedSource,
            EntityType = normalizedEntityType,
            CheckpointJson = checkpointJson.Trim(),
            UpdatedAt = now
        };
    }

    public Result Advance(string checkpointJson, DateTime successfulSyncAt, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(checkpointJson))
        {
            return Result.Failure(SyncCheckpointErrors.CheckpointRequired);
        }

        CheckpointJson = checkpointJson.Trim();
        LastSuccessfulSyncAt = successfulSyncAt;
        UpdatedAt = now;
        return Result.Success();
    }
}
