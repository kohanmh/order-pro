using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Delete;

internal sealed class DeleteFeatureSnapshotCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteFeatureSnapshotCommand>
{
    public async Task<Result> Handle(DeleteFeatureSnapshotCommand request, CancellationToken cancellationToken)
    {
        CustomerFeatureSnapshot? snapshot = await store.GetFeatureSnapshotAsync(request.Id, cancellationToken);
        if (snapshot is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        store.RemoveFeatureSnapshot(snapshot);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
