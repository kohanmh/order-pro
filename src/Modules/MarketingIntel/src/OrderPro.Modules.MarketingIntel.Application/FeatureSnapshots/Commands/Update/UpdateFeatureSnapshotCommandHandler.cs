using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Update;

internal sealed class UpdateFeatureSnapshotCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateFeatureSnapshotCommand>
{
    public async Task<Result> Handle(UpdateFeatureSnapshotCommand request, CancellationToken cancellationToken)
    {
        CustomerFeatureSnapshot? snapshot = await store.GetFeatureSnapshotAsync(request.Id, cancellationToken);
        if (snapshot is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = snapshot.Update(request.Version, request.ValuesJson, request.CustomerId);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
