using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public static class ImportBatchErrors
{
    public static Error NotFound(Guid batchId) =>
        Error.NotFound(
            "ImportBatches.NotFound",
            $"The import batch with the identifier {batchId} was not found");

    public static readonly Error SourceCodeRequired =
        Error.Problem("ImportBatches.SourceCodeRequired", "Source code is required");

    public static readonly Error EntityTypeRequired =
        Error.Problem("ImportBatches.EntityTypeRequired", "Entity type is required");

    public static readonly Error AlreadyExists =
        Error.Conflict(
            "ImportBatches.AlreadyExists",
            "An import batch for this source, entity type and source batch already exists");

    public static readonly Error InvalidTransition =
        Error.Problem("ImportBatches.InvalidTransition", "The import batch status transition is not allowed");

    public static readonly Error ConcurrentUpdate =
        Error.Conflict(
            "ImportBatches.ConcurrentUpdate",
            "The import batch was modified by another process");
}
