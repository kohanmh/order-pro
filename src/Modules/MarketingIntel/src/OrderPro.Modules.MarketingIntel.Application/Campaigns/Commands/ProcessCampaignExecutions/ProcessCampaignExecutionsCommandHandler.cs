using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.ProcessCampaignExecutions;

internal sealed class ProcessCampaignExecutionsCommandHandler(
    IIntelCampaignCommandRepository intelCampaignCommands,
    ICampaignAssignmentCommandRepository campaignAssignmentCommands,
    ICampaignExecutionCommandRepository campaignExecutionCommands,
    IKillSwitchCommandRepository killSwitchCommands,
    IBlacklistEntryCommandRepository blacklistEntryCommands,
    IConsentRecordCommandRepository consentRecordCommands,
    ICustomerScoreCommandRepository customerScoreCommands,
    IChannelDeliveryLogCommandRepository channelDeliveryLogCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IInventoryStockClient stock)
    : ICommandHandler<ProcessCampaignExecutionsCommand, int>
{
    public async Task<Result<int>> Handle(ProcessCampaignExecutionsCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        IReadOnlyList<IntelCampaign> campaigns = await intelCampaignCommands.ListCampaignsAsync(cancellationToken);
        foreach (IntelCampaign campaign in campaigns.Where(item => item.Status == CampaignStatus.Running))
        {
            foreach (CampaignAssignment assignment in await campaignAssignmentCommands.ListAssignmentsAsync(campaign.Id, cancellationToken))
            {
                if (await campaignExecutionCommands.ExecutionExistsAsync(campaign.Id, assignment.UserId, cancellationToken))
                {
                    continue;
                }

                campaignExecutionCommands.Add(CampaignExecution.Pending(campaign.Id, assignment.UserId, now));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        int processed = 0;
        IReadOnlyList<KillSwitch> switches = await killSwitchCommands.GetKillSwitchesAsync(cancellationToken);
        foreach (CampaignExecution execution in await campaignExecutionCommands.ListPendingExecutionsAsync(cancellationToken))
        {
            IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(execution.CampaignId, cancellationToken);
            if (campaign is null)
            {
                continue;
            }

            if (campaign.ScheduledAtUtc is DateTime scheduled && scheduled > now)
            {
                Result delayed = execution.Mark(ExecutionStatus.Skipped, now, CampaignSendGates.NotScheduled);
                if (delayed.IsSuccess)
                {
                    processed++;
                }

                continue;
            }

            CampaignAssignment? assignment = (await campaignAssignmentCommands.ListAssignmentsAsync(campaign.Id, cancellationToken))
                .FirstOrDefault(item => item.UserId == execution.UserId);
            bool blacklisted = await blacklistEntryCommands.IsBlacklistedAsync(execution.UserId, string.Empty, cancellationToken);
            ConsentRecord? consent = await consentRecordCommands.LatestConsentAsync(
                execution.UserId,
                string.Empty,
                campaign.Channel,
                ConsentPurpose.Marketing,
                cancellationToken);
            CustomerScore? churn = await customerScoreCommands.GetScoreAsync(execution.UserId, "churn_score", cancellationToken);
            CustomerScore? propensity = await customerScoreCommands.GetScoreAsync(execution.UserId, "propensity_score", cancellationToken);
            bool inStock = await stock.IsInStockAsync(campaign.RequireInStockProductId, cancellationToken);
            DateTime since = now.AddHours(-campaign.FrequencyCapHours);
            int recent = await channelDeliveryLogCommands.CountDeliveriesAsync(execution.UserId, campaign.Channel, since, cancellationToken);
            string? skip = CampaignSendGates.EvaluateSkipReason(
                assignment is not null && assignment.Variant == AssignmentVariant.Control,
                blacklisted,
                consent is not null && consent.Decision == ConsentDecision.Granted,
                campaign.MinChurnScore,
                churn?.Value,
                campaign.MinPropensityScore,
                propensity?.Value,
                inStock,
                campaign.BudgetLimit,
                campaign.BudgetSpent,
                campaign.CostPerMessage,
                recent,
                campaign.FrequencyCapCount,
                KillSwitch.Blocks(campaign.Channel, switches) || campaign.KillRequested);
            ExecutionStatus next;
            if (skip is not null)
            {
                next = ExecutionStatus.Skipped;
            }
            else
            {
                next = ExecutionStatus.Sent;
                campaign.RecordMessageCost();
                channelDeliveryLogCommands.Add(ChannelDeliveryLog.Queue(execution.UserId, campaign.Channel, campaign.Id, execution.Id, now));
            }

            Result marked = execution.Mark(next, now, skip);
            if (marked.IsSuccess)
            {
                processed++;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return processed;
    }
}
