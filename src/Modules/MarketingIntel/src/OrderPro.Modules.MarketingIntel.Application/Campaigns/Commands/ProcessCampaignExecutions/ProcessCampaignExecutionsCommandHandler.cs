using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.ProcessCampaignExecutions;

internal sealed class ProcessCampaignExecutionsCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IInventoryStockClient stock)
    : ICommandHandler<ProcessCampaignExecutionsCommand, int>
{
    public async Task<Result<int>> Handle(ProcessCampaignExecutionsCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        IReadOnlyList<IntelCampaign> campaigns = await store.ListCampaignsAsync(cancellationToken);
        foreach (IntelCampaign campaign in campaigns.Where(item => item.Status == CampaignStatus.Running))
        {
            foreach (CampaignAssignment assignment in await store.ListAssignmentsAsync(campaign.Id, cancellationToken))
            {
                if (await store.ExecutionExistsAsync(campaign.Id, assignment.UserId, cancellationToken))
                {
                    continue;
                }

                store.AddExecution(CampaignExecution.Pending(campaign.Id, assignment.UserId, now));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        int processed = 0;
        IReadOnlyList<KillSwitch> switches = await store.GetKillSwitchesAsync(cancellationToken);
        foreach (CampaignExecution execution in await store.ListPendingExecutionsAsync(cancellationToken))
        {
            IntelCampaign? campaign = await store.GetCampaignAsync(execution.CampaignId, cancellationToken);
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

            CampaignAssignment? assignment = (await store.ListAssignmentsAsync(campaign.Id, cancellationToken))
                .FirstOrDefault(item => item.UserId == execution.UserId);
            bool blacklisted = await store.IsBlacklistedAsync(execution.UserId, string.Empty, cancellationToken);
            ConsentRecord? consent = await store.LatestConsentAsync(
                execution.UserId,
                string.Empty,
                campaign.Channel,
                ConsentPurpose.Marketing,
                cancellationToken);
            CustomerScore? churn = await store.GetScoreAsync(execution.UserId, "churn_score", cancellationToken);
            CustomerScore? propensity = await store.GetScoreAsync(execution.UserId, "propensity_score", cancellationToken);
            bool inStock = await stock.IsInStockAsync(campaign.RequireInStockProductId, cancellationToken);
            DateTime since = now.AddHours(-campaign.FrequencyCapHours);
            int recent = await store.CountDeliveriesAsync(execution.UserId, campaign.Channel, since, cancellationToken);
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
                store.AddDeliveryLog(ChannelDeliveryLog.Queue(execution.UserId, campaign.Channel, campaign.Id, execution.Id, now));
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
