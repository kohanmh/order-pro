using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.UpdateImportRecord;

public sealed record UpdateImportRecordCommand(
    long Id,
    ImportRecordStatus Status,
    string? LastError = null,
    DateTime? NextRetryAt = null) : ICommand;
