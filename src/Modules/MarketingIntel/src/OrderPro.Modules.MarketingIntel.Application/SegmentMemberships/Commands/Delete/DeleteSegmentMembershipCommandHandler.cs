using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Delete;

internal sealed class DeleteSegmentMembershipCommandHandler(ISegmentMembershipCommandRepository segmentMembershipCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSegmentMembershipCommand>
{
    public async Task<Result> Handle(DeleteSegmentMembershipCommand request, CancellationToken cancellationToken)
    {
        SegmentMembership? membership = await segmentMembershipCommands.GetByIdAsync(request.Id, cancellationToken);
        if (membership is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        segmentMembershipCommands.Delete(membership);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
