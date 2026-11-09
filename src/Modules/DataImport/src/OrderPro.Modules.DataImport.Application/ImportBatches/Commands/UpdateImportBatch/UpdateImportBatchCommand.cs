using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.DataImport.Domain.ImportBatches;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.UpdateImportBatch;

public sealed record UpdateImportBatchCommand(
    Guid Id,
    ImportBatchStatus Status) : ICommand;
