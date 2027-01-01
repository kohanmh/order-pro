using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.AddSegmentMember;

internal sealed class AddSegmentMemberCommandHandler(
    ISegmentDefinitionCommandRepository segmentDefinitionCommands,
    ISegmentMembershipCommandRepository segmentMembershipCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AddSegmentMemberCommand, Guid>
{
    public async Task<Result<Guid>> Handle(AddSegmentMemberCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await segmentDefinitionCommands.GetByIdAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        if (await segmentMembershipCommands.MembershipExistsAsync(request.SegmentId, request.UserId, cancellationToken))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Conflict);
        }

        Result<SegmentMembership> created = SegmentMembership.Add(
            request.SegmentId,
            request.UserId,
            clock.UtcNow,
            request.CustomerId,
            request.Reason,
            request.ValidFromUtc,
            request.ValidToUtc);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        segmentMembershipCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
