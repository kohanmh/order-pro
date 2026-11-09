using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

internal sealed class UpdateSyncCheckpointCommandHandler(
    ISyncCheckpointRepository checkpoints,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSyncCheckpointCommand>
{
    public async Task<Result> Handle(UpdateSyncCheckpointCommand request, CancellationToken cancellationToken)
    {
        SyncCheckpoint? checkpoint = await checkpoints.GetAsync(request.Id, cancellationToken);
        if (checkpoint is null)
        {
            return Result.Failure(SyncCheckpointErrors.NotFound(request.Id));
        }

        Result advanced = checkpoint.Advance(
            request.CheckpointJson,
            request.SuccessfulSyncAt,
            dateTimeProvider.UtcNow);

        if (advanced.IsFailure)
        {
            return advanced;
        }

        return await unitOfWork.SaveAsync(
            SyncCheckpointErrors.ConcurrentUpdate,
            SyncCheckpointErrors.ConcurrentUpdate,
            cancellationToken);
    }
}
