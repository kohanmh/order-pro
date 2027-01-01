using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

internal sealed class UpdateSyncCheckpointCommandHandler(
    ISyncCheckpointCommandRepository checkpoints,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSyncCheckpointCommand>
{
    public async Task<Result> Handle(UpdateSyncCheckpointCommand request, CancellationToken cancellationToken)
    {
        SyncCheckpoint? checkpoint = await checkpoints.GetByIdAsync(request.Id, cancellationToken);
        if (checkpoint is null)
        {
            return Result.Failure(SyncCheckpointErrors.NotFound(request.Id));
        }

        DateTime now = dateTimeProvider.UtcNow;

        Result updated = request.Status switch
        {
            SyncCheckpointStatus.Processing when request.LastProcessedId is not null =>
                checkpoint.AdvancePage(
                    request.LastProcessedId,
                    request.LastProcessedPage,
                    request.ExtractedRecords,
                    now),
            SyncCheckpointStatus.Processing =>
                checkpoint.MarkProcessing(now),
            SyncCheckpointStatus.Completed =>
                checkpoint.Complete(now),
            SyncCheckpointStatus.Failed =>
                checkpoint.Fail(now),
            _ => Result.Failure(SyncCheckpointErrors.StatusInvalid)
        };

        if (updated.IsFailure)
        {
            return updated;
        }

        return await unitOfWork.SaveAsync(
            SyncCheckpointErrors.ConcurrentUpdate,
            SyncCheckpointErrors.ConcurrentUpdate,
            cancellationToken);
    }
}
