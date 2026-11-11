using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public static class SyncCheckpointErrors
{
    public static Error NotFound(long id) =>
        Error.NotFound(
            "SyncCheckpoints.NotFound",
            $"The sync checkpoint with the identifier {id} was not found");

    public static Error NotFound(string sourceCode, string entityType, string publicationBatchId) =>
        Error.NotFound(
            "SyncCheckpoints.NotFound",
            $"The sync checkpoint for source '{sourceCode}', entity '{entityType}' and publication batch '{publicationBatchId}' was not found");

    public static readonly Error AlreadyExists =
        Error.Conflict(
            "SyncCheckpoints.AlreadyExists",
            "A sync checkpoint for this source, entity type and publication batch already exists");

    public static readonly Error SourceCodeRequired =
        Error.Problem("SyncCheckpoints.SourceCodeRequired", "Source code is required");

    public static readonly Error EntityTypeRequired =
        Error.Problem("SyncCheckpoints.EntityTypeRequired", "Entity type is required");

    public static readonly Error PublicationBatchIdRequired =
        Error.Problem("SyncCheckpoints.PublicationBatchIdRequired", "Publication batch id is required");

    public static readonly Error BatchSizeInvalid =
        Error.Problem("SyncCheckpoints.BatchSizeInvalid", "Batch size must be greater than zero");

    public static readonly Error LastProcessedIdRequired =
        Error.Problem("SyncCheckpoints.LastProcessedIdRequired", "Last processed id is required");

    public static readonly Error LastProcessedPageInvalid =
        Error.Problem("SyncCheckpoints.LastProcessedPageInvalid", "Last processed page cannot be negative");

    public static readonly Error ExtractedRecordsInvalid =
        Error.Problem("SyncCheckpoints.ExtractedRecordsInvalid", "Extracted records cannot be negative");

    public static readonly Error TotalRecordsInvalid =
        Error.Problem("SyncCheckpoints.TotalRecordsInvalid", "Total records cannot be negative");

    public static readonly Error StatusInvalid =
        Error.Problem("SyncCheckpoints.StatusInvalid", "Sync checkpoint status is invalid");

    public static readonly Error ConcurrentUpdate =
        Error.Conflict(
            "SyncCheckpoints.ConcurrentUpdate",
            "The sync checkpoint was modified by another process");
}
