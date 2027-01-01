using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;

internal sealed class CreateSyncCheckpointCommandHandler(
    ISyncCheckpointCommandRepository checkpoints,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateSyncCheckpointCommand, long>
{
    public async Task<Result<long>> Handle(CreateSyncCheckpointCommand request, CancellationToken cancellationToken)
    {
        SyncCheckpoint? existing = await checkpoints.GetByPublicationAsync(
            request.SourceCode,
            request.EntityType,
            request.PublicationBatchId,
            cancellationToken);

        if (existing is not null)
        {
            return Result.Failure<long>(SyncCheckpointErrors.AlreadyExists);
        }

        Result<SyncCheckpoint> created = SyncCheckpoint.Create(
            request.SourceCode,
            request.EntityType,
            request.PublicationBatchId,
            request.BatchSize,
            request.TotalRecords,
            dateTimeProvider.UtcNow);

        if (created.IsFailure)
        {
            return Result.Failure<long>(created.Error);
        }

        checkpoints.Add(created.Value);

        Result saved = await unitOfWork.SaveAsync(
            SyncCheckpointErrors.ConcurrentUpdate,
            SyncCheckpointErrors.ConcurrentUpdate,
            cancellationToken);

        return saved.IsFailure
            ? Result.Failure<long>(saved.Error)
            : created.Value.Id;
    }
}
