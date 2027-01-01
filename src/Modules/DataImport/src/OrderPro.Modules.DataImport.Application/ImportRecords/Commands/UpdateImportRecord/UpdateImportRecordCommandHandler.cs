using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.UpdateImportRecord;

internal sealed class UpdateImportRecordCommandHandler(
    IImportRecordCommandRepository records,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateImportRecordCommand>
{
    public async Task<Result> Handle(UpdateImportRecordCommand request, CancellationToken cancellationToken)
    {
        ImportRecord? record = await records.GetByIdAsync(request.Id, cancellationToken);
        if (record is null)
        {
            return Result.Failure(ImportRecordErrors.NotFound(request.Id));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result transition = request.Status switch
        {
            ImportRecordStatus.Processing => record.MarkProcessing(),
            ImportRecordStatus.Succeeded => record.MarkSucceeded(now),
            ImportRecordStatus.Failed => record.MarkFailed(request.LastError, request.NextRetryAt, now),
            ImportRecordStatus.Skipped => record.MarkSkipped(request.LastError, now),
            _ => Result.Failure(ImportRecordErrors.InvalidTransition)
        };

        if (transition.IsFailure)
        {
            return transition;
        }

        return await unitOfWork.SaveAsync(
            ImportRecordErrors.ConcurrentUpdate,
            ImportRecordErrors.ConcurrentUpdate,
            cancellationToken);
    }
}
