using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.CreateImportRecord;

internal sealed class CreateImportRecordCommandHandler(
    IImportBatchCommandRepository batches,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateImportRecordCommand, long>
{
    public async Task<Result<long>> Handle(CreateImportRecordCommand request, CancellationToken cancellationToken)
    {
        ImportBatch? batch = await batches.GetByIdAsync(request.BatchId, cancellationToken);
        if (batch is null)
        {
            return Result.Failure<long>(ImportBatchErrors.NotFound(request.BatchId));
        }

        Result<ImportRecord> created = batch.AddRecord(
            request.ExternalId,
            request.SourceVersion,
            request.Payload,
            dateTimeProvider.UtcNow);

        if (created.IsFailure)
        {
            return Result.Failure<long>(created.Error);
        }

        Result saved = await unitOfWork.SaveAsync(
            ImportRecordErrors.ConcurrentUpdate,
            ImportRecordErrors.ConcurrentUpdate,
            cancellationToken);

        return saved.IsFailure
            ? Result.Failure<long>(saved.Error)
            : created.Value.Id;
    }
}
