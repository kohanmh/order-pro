using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using OrderPro.Modules.MarketingIntel.Application.Segments;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Commands;

public sealed record UpdateSegmentCommand(Guid Id, string Name, string? RuleJson) : ICommand;

internal sealed class UpdateSegmentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateSegmentCommand>
{
    public async Task<Result> Handle(UpdateSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.Id, cancellationToken);
        if (segment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = segment.Update(request.Name, request.RuleJson);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record PreviewSegmentCommand(Guid? SegmentId, string? RuleJson) : ICommand<SegmentPreview>;

internal sealed class PreviewSegmentCommandHandler(
    IMarketingIntelRepository store,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<PreviewSegmentCommand, SegmentPreview>
{
    public async Task<Result<SegmentPreview>> Handle(PreviewSegmentCommand request, CancellationToken cancellationToken)
    {
        string json = request.RuleJson ?? "{}";
        if (request.SegmentId is Guid id)
        {
            SegmentDefinition? segment = await store.GetSegmentAsync(id, cancellationToken);
            if (segment is null)
            {
                return Result.Failure<SegmentPreview>(MarketingIntelErrors.NotFound);
            }

            json = segment.RuleJson;
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await store.ListRfmAsync(cancellationToken);
        (IReadOnlyDictionary<Guid, int> byCustomer, IReadOnlyDictionary<Guid, int> byUser) =
            await SegmentAudience.LoadOrderCountsAsync(orderStats, events, rfm, json, cancellationToken);
        return SegmentRuleEvaluator.Evaluate(json, events, scores, clock.UtcNow, rfm, byCustomer, byUser);
    }
}

public sealed record MaterializeSegmentCommand(Guid SegmentId) : ICommand<int>;

internal sealed class MaterializeSegmentCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<MaterializeSegmentCommand, int>
{
    public async Task<Result<int>> Handle(MaterializeSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure<int>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await store.ListRfmAsync(cancellationToken);
        (IReadOnlyDictionary<Guid, int> byCustomer, IReadOnlyDictionary<Guid, int> byUser) =
            await SegmentAudience.LoadOrderCountsAsync(orderStats, events, rfm, segment.RuleJson, cancellationToken);
        SegmentPreview preview = SegmentRuleEvaluator.Evaluate(
            segment.RuleJson,
            events,
            scores,
            clock.UtcNow,
            rfm,
            byCustomer,
            byUser);
        int added = 0;
        DateTime now = clock.UtcNow;
        foreach (Guid userId in preview.UserIds)
        {
            if (await store.MembershipExistsAsync(request.SegmentId, userId, cancellationToken))
            {
                continue;
            }

            store.AddMembership(SegmentMembership.Add(request.SegmentId, userId, now));
            added++;
        }

        store.AddAudit(IntelAuditLog.Record(null, "segment.materialize", request.SegmentId.ToString("D"), now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return added;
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

public sealed record CreateContentDraftCommand(Guid CampaignId, string Title, string? Body) : ICommand<Guid>;

internal sealed class CreateContentDraftCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CreateContentDraftCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateContentDraftCommand request, CancellationToken cancellationToken)
    {
        if (await store.GetCampaignAsync(request.CampaignId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        Result<ContentDraft> created = ContentDraft.Create(request.CampaignId, request.Title, request.Body, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddContentDraft(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record CreateOutboundWebhookCommand(string Name, string Destination, string Secret, string? EventsJson) : ICommand<Guid>;

internal sealed class CreateOutboundWebhookCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CreateOutboundWebhookCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        Result<OutboundWebhook> created = OutboundWebhook.Create(
            request.Name,
            request.Destination,
            request.Secret,
            request.EventsJson,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddWebhook(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record ToggleOutboundWebhookCommand(Guid Id) : ICommand;

internal sealed class ToggleOutboundWebhookCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleOutboundWebhookCommand>
{
    public async Task<Result> Handle(ToggleOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        webhook.Toggle();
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

public sealed record ApplyDeliveryCallbackCommand(
    string ExternalId,
    DeliveryStatus Status,
    string? Provider,
    string? ErrorCode) : ICommand;

internal sealed class ApplyDeliveryCallbackCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ApplyDeliveryCallbackCommand>
{
    public async Task<Result> Handle(ApplyDeliveryCallbackCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalId))
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        ChannelDeliveryLog? log = await store.GetDeliveryByExternalIdAsync(request.ExternalId.Trim(), cancellationToken);
        if (log is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        log.ApplyCallback(request.Status, request.Provider, request.ExternalId, request.ErrorCode, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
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

public sealed record UpdateJourneyCommand(Guid Id, string Name, string? DefinitionJson, bool IsActive) : ICommand;

internal sealed class UpdateJourneyCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateJourneyCommand>
{
    public async Task<Result> Handle(UpdateJourneyCommand request, CancellationToken cancellationToken)
    {
        JourneyDefinition? journey = await store.GetJourneyAsync(request.Id, cancellationToken);
        if (journey is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = journey.Update(request.Name, request.DefinitionJson, request.IsActive);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record StartJourneyRunCommand(Guid JourneyId, Guid UserId) : ICommand<Guid>;

internal sealed class StartJourneyRunCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<StartJourneyRunCommand, Guid>
{
    public async Task<Result<Guid>> Handle(StartJourneyRunCommand request, CancellationToken cancellationToken)
    {
        if (await store.GetJourneyAsync(request.JourneyId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        Result<JourneyRun> created = JourneyRun.Start(request.JourneyId, request.UserId, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddJourneyRun(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record AdvanceJourneyRunCommand(Guid Id, string? Step) : ICommand;
public sealed record CompleteJourneyRunCommand(Guid Id) : ICommand;
public sealed record CancelJourneyRunCommand(Guid Id) : ICommand;

internal sealed class JourneyRunTransitionHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdvanceJourneyRunCommand>,
      ICommandHandler<CompleteJourneyRunCommand>,
      ICommandHandler<CancelJourneyRunCommand>
{
    public async Task<Result> Handle(AdvanceJourneyRunCommand request, CancellationToken cancellationToken)
    {
        JourneyRun? run = await store.GetJourneyRunAsync(request.Id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = run.Advance(request.Step, clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public Task<Result> Handle(CompleteJourneyRunCommand request, CancellationToken cancellationToken) =>
        Finish(request.Id, run => run.Complete(clock.UtcNow), cancellationToken);

    public Task<Result> Handle(CancelJourneyRunCommand request, CancellationToken cancellationToken) =>
        Finish(request.Id, run => run.Cancel(clock.UtcNow), cancellationToken);

    private async Task<Result> Finish(Guid id, Func<JourneyRun, Result> change, CancellationToken cancellationToken)
    {
        JourneyRun? run = await store.GetJourneyRunAsync(id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = change(run);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record CaptureFeatureSnapshotCommand(Guid UserId, string? Version, string? ValuesJson) : ICommand<Guid>;

internal sealed class CaptureFeatureSnapshotCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CaptureFeatureSnapshotCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CaptureFeatureSnapshotCommand request, CancellationToken cancellationToken)
    {
        Result<CustomerFeatureSnapshot> created = CustomerFeatureSnapshot.Capture(
            request.UserId,
            request.Version,
            request.ValuesJson,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddFeatureSnapshot(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

internal static class SegmentAudience
{
    public static async Task<(IReadOnlyDictionary<Guid, int> ByCustomer, IReadOnlyDictionary<Guid, int> ByUser)>
        LoadOrderCountsAsync(
            IOrderStatsClient orderStats,
            IReadOnlyList<CustomerEvent> events,
            IReadOnlyList<CustomerRfm> rfm,
            string ruleJson,
            CancellationToken cancellationToken)
    {
        int days = SegmentRuleEvaluator.ExtractOrderCountDays(ruleJson);
        Guid[] customerIds =
        [
            .. events.Where(item => item.CustomerId is Guid).Select(item => item.CustomerId!.Value),
            .. rfm.Select(item => item.CustomerId)
        ];
        IReadOnlyList<IntelOrderCountDto> rows = await orderStats.CountAsync(customerIds, days, cancellationToken);
        var byCustomer = rows
            .GroupBy(item => item.CustomerId)
            .ToDictionary(group => group.Key, group => group.First().Count);
        var byUser = new Dictionary<Guid, int>();
        foreach (CustomerRfm item in rfm)
        {
            if (item.UserId is Guid user && byCustomer.TryGetValue(item.CustomerId, out int count))
            {
                byUser[user] = count;
            }
        }

        foreach (CustomerEvent item in events)
        {
            if (item.UserId is Guid user
                && item.CustomerId is Guid customer
                && byCustomer.TryGetValue(customer, out int count))
            {
                byUser[user] = count;
            }
        }

        return (byCustomer, byUser);
    }
}

public sealed record ApproveContentDraftCommand(Guid Id, Guid ApproverId) : ICommand;

internal sealed class ApproveContentDraftCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ApproveContentDraftCommand>
{
    public async Task<Result> Handle(ApproveContentDraftCommand request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await store.GetDraftAsync(request.Id, cancellationToken);
        if (draft is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result approved = draft.Approve(request.ApproverId, clock.UtcNow);
        if (approved.IsFailure)
        {
            return approved;
        }

        store.AddAudit(IntelAuditLog.Record(request.ApproverId, "content.approve", request.Id.ToString("D"), clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SetWebhookActiveCommand(Guid Id, bool IsActive) : ICommand;

internal sealed class SetWebhookActiveCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<SetWebhookActiveCommand>
{
    public async Task<Result> Handle(SetWebhookActiveCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (webhook.IsActive != request.IsActive)
        {
            webhook.Toggle();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RegisterModelCommand(
    string Name,
    string Version,
    string? MetricsJson,
    string? FeatureSchemaJson,
    Guid? OwnerId,
    string? Notes) : ICommand<Guid>;

internal sealed class RegisterModelCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<RegisterModelCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterModelCommand request, CancellationToken cancellationToken)
    {
        if (await store.GetModelByNameVersionAsync(
                (request.Name ?? string.Empty).Trim(),
                (request.Version ?? string.Empty).Trim(),
                cancellationToken) is not null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Conflict);
        }

        Result<ModelRegistry> created = ModelRegistry.Register(
            request.Name ?? string.Empty,
            request.Version ?? string.Empty,
            request.MetricsJson,
            request.FeatureSchemaJson,
            request.OwnerId,
            request.Notes,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddModel(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record TransitionModelCommand(Guid Id, string Status) : ICommand;

internal sealed class TransitionModelCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<TransitionModelCommand>
{
    public async Task<Result> Handle(TransitionModelCommand request, CancellationToken cancellationToken)
    {
        ModelRegistry? model = await store.GetModelAsync(request.Id, cancellationToken);
        if (model is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = model.Transition(request.Status);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
