using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Commands;

public sealed record CreateBlacklistCommand(Guid? UserId, string? Destination, string? Reason) : ICommand<Guid>;

internal sealed class CreateBlacklistCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateBlacklistCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBlacklistCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId is null && string.IsNullOrWhiteSpace(request.Destination))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        var entry = BlacklistEntry.Create(request.UserId, request.Destination, request.Reason, clock.UtcNow);
        store.AddBlacklist(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return entry.Id;
    }
}

public sealed record ToggleBlacklistCommand(Guid Id) : ICommand;

internal sealed class ToggleBlacklistCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleBlacklistCommand>
{
    public async Task<Result> Handle(ToggleBlacklistCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await store.GetBlacklistAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        entry.Toggle();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record CreateSegmentCommand(string Name, string? RuleJson) : ICommand<Guid>;

internal sealed class CreateSegmentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateSegmentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateSegmentCommand request, CancellationToken cancellationToken)
    {
        Result<SegmentDefinition> created = SegmentDefinition.Create(request.Name, request.RuleJson, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddSegment(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record AddSegmentMemberCommand(Guid SegmentId, Guid UserId) : ICommand;

internal sealed class AddSegmentMemberCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AddSegmentMemberCommand>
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

public sealed record CreateJourneyCommand(string Name, string? DefinitionJson) : ICommand<Guid>;

internal sealed class CreateJourneyCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateJourneyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateJourneyCommand request, CancellationToken cancellationToken)
    {
        Result<JourneyDefinition> created = JourneyDefinition.Create(request.Name, request.DefinitionJson, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddJourney(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record CreateExperimentCommand(string Name, string? Hypothesis) : ICommand<Guid>;

internal sealed class CreateExperimentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateExperimentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateExperimentCommand request, CancellationToken cancellationToken)
    {
        Result<ExperimentDefinition> created = ExperimentDefinition.Create(request.Name, request.Hypothesis, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddExperiment(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record RecordCustomerScoreCommand(Guid UserId, string ScoreName, decimal Value) : ICommand<Guid>;

internal sealed class RecordCustomerScoreCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<RecordCustomerScoreCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordCustomerScoreCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        CustomerScore? existing = await store.GetScoreAsync(request.UserId, request.ScoreName.Trim(), cancellationToken);
        if (existing is not null)
        {
            existing.Replace(request.Value, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<CustomerScore> created = CustomerScore.Record(request.UserId, request.ScoreName, request.Value, now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddScore(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
