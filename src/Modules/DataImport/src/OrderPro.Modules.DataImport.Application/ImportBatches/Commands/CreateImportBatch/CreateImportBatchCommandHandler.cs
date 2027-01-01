using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.CreateImportBatch;

internal sealed class CreateImportBatchCommandHandler(
    IImportBatchCommandRepository batches,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateImportBatchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateImportBatchCommand request, CancellationToken cancellationToken)
    {
        Result<ImportBatch> created = ImportBatch.Create(request.SourceCode,request.EntityType,request.SourceBatchId,dateTimeProvider.UtcNow);

        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        batches.Add(created.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return created.Value.Id;
    }
}
