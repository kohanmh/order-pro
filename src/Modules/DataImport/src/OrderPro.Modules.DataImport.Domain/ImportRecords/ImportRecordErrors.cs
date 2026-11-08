using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public static class ImportRecordErrors
{
    public static Error NotFound(long recordId) =>
        Error.NotFound(
            "ImportRecords.NotFound",
            $"The import record with the identifier {recordId} was not found");

    public static readonly Error BatchIdRequired =
        Error.Problem("ImportRecords.BatchIdRequired", "Batch id is required");

    public static readonly Error ExternalIdRequired =
        Error.Problem("ImportRecords.ExternalIdRequired", "External id is required");

    public static readonly Error PayloadRequired =
        Error.Problem("ImportRecords.PayloadRequired", "Payload is required");

    public static readonly Error InvalidTransition =
        Error.Problem("ImportRecords.InvalidTransition", "The import record status transition is not allowed");

    public static readonly Error ConcurrentUpdate =
        Error.Conflict(
            "ImportRecords.ConcurrentUpdate",
            "The import record was modified by another process");
}
