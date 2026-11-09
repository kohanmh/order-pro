using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.CreateImportBatch;

public sealed record CreateImportBatchCommand(
    string SourceCode,
    string EntityType,
    string? SourceBatchId = null) : ICommand<Guid>;
