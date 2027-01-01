using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.UpdateImportBatch;

internal sealed class UpdateImportBatchCommandHandler(
    IImportBatchCommandRepository batches,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateImportBatchCommand>
{
    public async Task<Result> Handle(UpdateImportBatchCommand request, CancellationToken cancellationToken)
    {
        ImportBatch? batch = await batches.GetByIdAsync(request.Id, cancellationToken);
        if (batch is null)
        {
            return Result.Failure(ImportBatchErrors.NotFound(request.Id));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result transition = request.Status switch
        {
            ImportBatchStatus.Processing => batch.MarkProcessing(),
            ImportBatchStatus.Completed or ImportBatchStatus.CompletedWithErrors => batch.Complete(now),
            ImportBatchStatus.Failed => batch.Fail(now),
            _ => Result.Failure(ImportBatchErrors.InvalidTransition)
        };

        if (transition.IsFailure)
        {
            return transition;
        }

        return await unitOfWork.SaveAsync(
            ImportBatchErrors.ConcurrentUpdate,
            ImportBatchErrors.ConcurrentUpdate,
            cancellationToken);
    }
}
