using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Update;

internal sealed class UpdateSegmentMembershipCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateSegmentMembershipCommand>
{
    public async Task<Result> Handle(UpdateSegmentMembershipCommand request, CancellationToken cancellationToken)
    {
        SegmentMembership? membership = await store.GetMembershipAsync(request.Id, cancellationToken);
        if (membership is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        SegmentDefinition? segment = await store.GetSegmentAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (await store.MembershipExistsAsync(request.SegmentId, request.UserId, request.Id, cancellationToken))
        {
            return Result.Failure(MarketingIntelErrors.Conflict);
        }

        Result updated = membership.Update(
            request.SegmentId,
            request.UserId,
            request.CustomerId,
            request.Reason,
            request.ValidFromUtc,
            request.ValidToUtc);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
