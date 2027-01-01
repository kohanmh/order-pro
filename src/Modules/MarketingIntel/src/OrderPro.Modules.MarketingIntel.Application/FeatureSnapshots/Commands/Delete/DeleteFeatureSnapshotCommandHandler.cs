using OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Delete;

internal sealed class DeleteFeatureSnapshotCommandHandler(ICustomerFeatureSnapshotCommandRepository customerFeatureSnapshotCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteFeatureSnapshotCommand>
{
    public async Task<Result> Handle(DeleteFeatureSnapshotCommand request, CancellationToken cancellationToken)
    {
        CustomerFeatureSnapshot? snapshot = await customerFeatureSnapshotCommands.GetByIdAsync(request.Id, cancellationToken);
        if (snapshot is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        customerFeatureSnapshotCommands.Delete(snapshot);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
