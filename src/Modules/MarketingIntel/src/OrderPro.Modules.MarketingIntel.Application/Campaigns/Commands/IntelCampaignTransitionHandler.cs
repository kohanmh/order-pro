using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands;

internal sealed class IntelCampaignTransitionHandler(
    IIntelCampaignCommandRepository intelCampaignCommands,
    IKillSwitchCommandRepository killSwitchCommands,
    ICampaignAssignmentCommandRepository campaignAssignmentCommands,
    ISegmentMembershipCommandRepository segmentMembershipCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<SubmitIntelCampaignCommand>,
      ICommandHandler<ApproveIntelCampaignCommand>,
      ICommandHandler<LaunchIntelCampaignCommand>,
      ICommandHandler<StopIntelCampaignCommand>
{
    public async Task<Result> Handle(SubmitIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = campaign.Submit(clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(ApproveIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = campaign.Approve(request.ApproverId, clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(LaunchIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        IReadOnlyList<KillSwitch> switches = await killSwitchCommands.GetKillSwitchesAsync(cancellationToken);
        Result moved = campaign.Launch(clock.UtcNow, KillSwitch.Blocks(campaign.Channel, switches));
        if (moved.IsFailure)
        {
            return moved;
        }

        if (campaign.SegmentId is Guid segmentId && !await campaignAssignmentCommands.AssignmentExistsAsync(campaign.Id, cancellationToken))
        {
            IReadOnlyList<Guid> members = await segmentMembershipCommands.GetMemberIdsAsync(segmentId, cancellationToken);
            DateTime now = clock.UtcNow;
            foreach (Guid userId in members)
            {
                AssignmentVariant variant = campaign.ChooseVariant(userId);
                campaignAssignmentCommands.Add(CampaignAssignment.Create(
                    campaign.Id,
                    userId,
                    variant,
                    campaign.ChooseContent(userId, variant),
                    now));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(StopIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = campaign.Stop(clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
