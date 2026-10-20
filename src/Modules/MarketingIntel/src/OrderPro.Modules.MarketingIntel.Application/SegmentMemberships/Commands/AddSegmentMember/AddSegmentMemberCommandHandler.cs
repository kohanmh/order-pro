using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.AddSegmentMember;

internal sealed class AddSegmentMemberCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AddSegmentMemberCommand>
{
    public async Task<Result> Handle(AddSegmentMemberCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.SegmentId, cancellationToken);
        if (segment is null || request.UserId == Guid.Empty)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (await store.MembershipExistsAsync(request.SegmentId, request.UserId, cancellationToken))
        {
            return Result.Success();
        }

        store.AddMembership(SegmentMembership.Add(request.SegmentId, request.UserId, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
