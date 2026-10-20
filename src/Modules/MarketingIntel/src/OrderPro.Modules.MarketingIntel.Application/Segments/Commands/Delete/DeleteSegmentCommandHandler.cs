using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Delete;

internal sealed class DeleteSegmentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSegmentCommand>
{
    public async Task<Result> Handle(DeleteSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.Id, cancellationToken);
        if (segment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        store.RemoveSegment(segment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
