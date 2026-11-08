using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public static class SyncCheckpointErrors
{
    public static Error NotFound(string sourceCode, string entityType) =>
        Error.NotFound(
            "SyncCheckpoints.NotFound",
            $"The sync checkpoint for source '{sourceCode}' and entity '{entityType}' was not found");

    public static readonly Error SourceCodeRequired =
        Error.Problem("SyncCheckpoints.SourceCodeRequired", "Source code is required");

    public static readonly Error EntityTypeRequired =
        Error.Problem("SyncCheckpoints.EntityTypeRequired", "Entity type is required");

    public static readonly Error CheckpointRequired =
        Error.Problem("SyncCheckpoints.CheckpointRequired", "Checkpoint json is required");

    public static readonly Error ConcurrentUpdate =
        Error.Conflict(
            "SyncCheckpoints.ConcurrentUpdate",
            "The sync checkpoint was modified by another process");
}
