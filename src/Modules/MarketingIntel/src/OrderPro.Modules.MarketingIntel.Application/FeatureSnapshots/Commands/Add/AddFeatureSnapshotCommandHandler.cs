using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Add;

internal sealed class AddFeatureSnapshotCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<AddFeatureSnapshotCommand, Guid>
{
    public async Task<Result<Guid>> Handle(AddFeatureSnapshotCommand request, CancellationToken cancellationToken)
    {
        Result<CustomerFeatureSnapshot> created = CustomerFeatureSnapshot.Capture(
            request.UserId,
            request.Version,
            request.ValuesJson,
            clock.UtcNow,
            request.CustomerId);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddFeatureSnapshot(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
