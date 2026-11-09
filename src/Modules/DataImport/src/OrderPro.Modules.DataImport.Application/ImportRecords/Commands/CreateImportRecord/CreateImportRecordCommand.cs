using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.CreateImportRecord;

public sealed record CreateImportRecordCommand(
    Guid BatchId,
    string ExternalId,
    string Payload,
    string? SourceVersion = null) : ICommand<long>;
