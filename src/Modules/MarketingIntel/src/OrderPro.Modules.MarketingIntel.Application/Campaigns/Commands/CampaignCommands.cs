using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands;

public sealed record CreateIntelCampaignCommand(
    string Title,
    string? Objective,
    IntelChannel Channel,
    Guid? SegmentId,
    decimal ControlRate,
    decimal VariantBRate,
    int FrequencyCapCount,
    int FrequencyCapHours,
    string? MessageTitle,
    string? MessageBody,
    string? VariantBTitle,
    string? VariantBBody,
    Guid? CreatedBy,
    decimal? BudgetLimit = null,
    decimal CostPerMessage = 0,
    decimal? MinChurnScore = null,
    decimal? MinPropensityScore = null,
    Guid? RequireInStockProductId = null,
    string? Hypothesis = null,
    DateTime? ScheduledAtUtc = null,
    string? KpiName = null,
    int ConversionWindowDays = 14,
    string? ScenarioType = null) : ICommand<Guid>;

internal sealed class CreateIntelCampaignCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateIntelCampaignCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        Result<IntelCampaign> created = IntelCampaign.Create(
            request.Title,
            request.Objective,
            request.Channel,
            request.SegmentId,
            request.ControlRate,
            request.VariantBRate,
            request.FrequencyCapCount,
            request.FrequencyCapHours,
            request.MessageTitle,
            request.MessageBody,
            request.VariantBTitle,
            request.VariantBBody,
            request.CreatedBy,
            clock.UtcNow,
            request.BudgetLimit,
            request.CostPerMessage,
            request.MinChurnScore,
            request.MinPropensityScore,
            request.RequireInStockProductId,
            request.Hypothesis,
            request.ScheduledAtUtc,
            request.KpiName,
            request.ConversionWindowDays,
            request.ScenarioType);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddCampaign(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record SubmitIntelCampaignCommand(Guid Id) : ICommand;
public sealed record ApproveIntelCampaignCommand(Guid Id, Guid ApproverId) : ICommand;
public sealed record LaunchIntelCampaignCommand(Guid Id) : ICommand;
public sealed record StopIntelCampaignCommand(Guid Id) : ICommand;

internal sealed class IntelCampaignTransitionHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<SubmitIntelCampaignCommand>,
      ICommandHandler<ApproveIntelCampaignCommand>,
      ICommandHandler<LaunchIntelCampaignCommand>,
      ICommandHandler<StopIntelCampaignCommand>
{
    public async Task<Result> Handle(SubmitIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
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
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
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
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        IReadOnlyList<KillSwitch> switches = await store.GetKillSwitchesAsync(cancellationToken);
        Result moved = campaign.Launch(clock.UtcNow, KillSwitch.Blocks(campaign.Channel, switches));
        if (moved.IsFailure)
        {
            return moved;
        }

        if (campaign.SegmentId is Guid segmentId && !await store.AssignmentExistsAsync(campaign.Id, cancellationToken))
        {
            IReadOnlyList<Guid> members = await store.GetMemberIdsAsync(segmentId, cancellationToken);
            DateTime now = clock.UtcNow;
            foreach (Guid userId in members)
            {
                AssignmentVariant variant = campaign.ChooseVariant(userId);
                store.AddAssignment(CampaignAssignment.Create(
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
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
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

public sealed record UpdateIntelCampaignCommand(
    Guid Id,
    string Title,
    string? Objective,
    Guid? SegmentId,
    decimal ControlRate,
    decimal VariantBRate,
    int FrequencyCapCount,
    int FrequencyCapHours,
    string? MessageTitle,
    string? MessageBody,
    string? VariantBTitle,
    string? VariantBBody,
    string? LandingPath,
    decimal? BudgetLimit = null,
    decimal CostPerMessage = 0,
    decimal? MinChurnScore = null,
    decimal? MinPropensityScore = null,
    Guid? RequireInStockProductId = null,
    string? Hypothesis = null,
    DateTime? ScheduledAtUtc = null,
    string? KpiName = null,
    int ConversionWindowDays = 14,
    string? ScenarioType = null) : ICommand;

internal sealed class UpdateIntelCampaignCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpdateIntelCampaignCommand>
{
    public async Task<Result> Handle(UpdateIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = campaign.UpdateDraft(
            request.Title,
            request.Objective,
            request.SegmentId,
            request.ControlRate,
            request.VariantBRate,
            request.FrequencyCapCount,
            request.FrequencyCapHours,
            request.MessageTitle,
            request.MessageBody,
            request.VariantBTitle,
            request.VariantBBody,
            request.LandingPath,
            clock.UtcNow,
            request.BudgetLimit,
            request.CostPerMessage,
            request.MinChurnScore,
            request.MinPropensityScore,
            request.RequireInStockProductId,
            request.Hypothesis,
            request.ScheduledAtUtc,
            request.KpiName,
            request.ConversionWindowDays,
            request.ScenarioType);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RecordCampaignClickCommand(Guid CampaignId, Guid? UserId, Guid? ExecutionId) : ICommand<Guid>;

internal sealed class RecordCampaignClickCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<RecordCampaignClickCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordCampaignClickCommand request, CancellationToken cancellationToken)
    {
        if (await store.GetCampaignAsync(request.CampaignId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        var tracked = CustomerEvent.Track(
            "campaign_clicked",
            null,
            request.UserId,
            $$"""{"campaignId":"{{request.CampaignId:D}}","executionId":"{{request.ExecutionId:D}}"}""",
            clock.UtcNow);
        store.AddEvent(tracked);
        if (request.ExecutionId is Guid executionId)
        {
            CampaignExecution? execution = await store.GetExecutionAsync(executionId, cancellationToken);
            execution?.Convert(clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return tracked.Id;
    }
}

public sealed record ProcessCampaignExecutionsCommand : ICommand<int>;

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
