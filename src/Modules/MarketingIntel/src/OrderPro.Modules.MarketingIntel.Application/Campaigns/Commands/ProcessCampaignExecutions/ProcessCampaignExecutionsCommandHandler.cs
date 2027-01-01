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
    internal const int MaxStockRetries = 3;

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

                campaignExecutionCommands.Add(CampaignExecution.Pending(campaign.Id, assignment.UserId, now, assignment.CustomerId));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        int processed = 0;
        IReadOnlyList<KillSwitch> switches = await killSwitchCommands.GetKillSwitchesAsync(cancellationToken);
        IReadOnlyList<CampaignExecution> pending = await campaignExecutionCommands.ListPendingExecutionsAsync(cancellationToken);
        Dictionary<Guid, IntelCampaign> campaignsById = [];
        foreach (CampaignExecution execution in pending)
        {
            IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(execution.CampaignId, cancellationToken);
            if (campaign is not null)
            {
                campaignsById[campaign.Id] = campaign;
            }
        }

        Dictionary<Guid, InventoryStockCheck> stockByProduct = await CheckDistinctProductsAsync(
            campaignsById.Values,
            cancellationToken);
        Dictionary<Guid, InventoryStockCheck> sendTimeStock = await RecheckConfirmedAsync(
            stockByProduct,
            cancellationToken);

        foreach (CampaignExecution execution in pending)
        {
            if (!campaignsById.TryGetValue(execution.CampaignId, out IntelCampaign? campaign))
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

            InventoryStockCheck stockCheck = ResolveStock(campaign, sendTimeStock);
            if (stockCheck.Status == InventoryStockStatus.Unknown)
            {
                if (DeferOrFailUnknown(execution, now))
                {
                    processed++;
                }

                continue;
            }

            if (stockCheck.Status == InventoryStockStatus.Unauthorized)
            {
                Result denied = execution.Mark(ExecutionStatus.Failed, now);
                if (denied.IsSuccess)
                {
                    execution.RecordStockReview(now, stockCheck.PublicReason);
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
                stockCheck.AllowsSend,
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

    private async Task<Dictionary<Guid, InventoryStockCheck>> CheckDistinctProductsAsync(
        IEnumerable<IntelCampaign> campaigns,
        CancellationToken cancellationToken)
    {
        var results = new Dictionary<Guid, InventoryStockCheck>();
        foreach (Guid productId in campaigns
            .Select(campaign => campaign.RequireInStockProductId)
            .Where(id => id is Guid value && value != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct())
        {
            results[productId] = await stock.CheckAsync(productId, cancellationToken);
        }

        return results;
    }

    private async Task<Dictionary<Guid, InventoryStockCheck>> RecheckConfirmedAsync(
        Dictionary<Guid, InventoryStockCheck> previous,
        CancellationToken cancellationToken)
    {
        var results = new Dictionary<Guid, InventoryStockCheck>();
        foreach ((Guid productId, InventoryStockCheck check) in previous)
        {
            results[productId] = check.Status == InventoryStockStatus.Confirmed
                ? await stock.CheckAsync(productId, cancellationToken)
                : check;
        }

        return results;
    }

    private static InventoryStockCheck ResolveStock(
        IntelCampaign campaign,
        Dictionary<Guid, InventoryStockCheck> stockByProduct)
    {
        if (campaign.RequireInStockProductId is not Guid productId || productId == Guid.Empty)
        {
            return new InventoryStockCheck(InventoryStockStatus.ConditionOff, "stock_condition_off");
        }

        return stockByProduct.TryGetValue(productId, out InventoryStockCheck? check)
            ? check
            : new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_unchecked");
    }

    private static bool DeferOrFailUnknown(CampaignExecution execution, DateTime now)
    {
        int attempt = ReadAttempt(execution.DecisionReason) + 1;
        if (attempt >= MaxStockRetries)
        {
            Result failed = execution.Mark(ExecutionStatus.Failed, now);
            if (failed.IsSuccess)
            {
                execution.RecordStockReview(now, "stock_unverified");
            }

            return failed.IsSuccess;
        }

        return execution.RecordStockReview(now, $"stock_unknown:{attempt}").IsSuccess;
    }

    private static int ReadAttempt(string decisionReason)
    {
        const string prefix = "stock_unknown:";
        if (!decisionReason.StartsWith(prefix, StringComparison.Ordinal))
        {
            return 0;
        }

        return int.TryParse(decisionReason[prefix.Length..], out int attempt) ? attempt : 0;
    }
}