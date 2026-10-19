using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Commands;

public sealed record CreateSalesPolicyCommand(string Name, string? RuleJson) : ICommand<Guid>;

internal sealed class CreateSalesPolicyCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateSalesPolicyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateSalesPolicyCommand request, CancellationToken cancellationToken)
    {
        Result<SalesPolicy> created = SalesPolicy.Create(request.Name, request.RuleJson, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddPolicy(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record OpenSalesOpportunityCommand(
    Guid CustomerId,
    Guid? ProductId,
    string Title,
    decimal Score,
    Guid? StoreId = null,
    Guid? UserId = null,
    string? Reason = null,
    string? Source = null,
    string? OpportunityType = null,
    string? MetadataJson = null,
    DateTime? ExpiresAtUtc = null) : ICommand<Guid>;

internal sealed class OpenSalesOpportunityCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<OpenSalesOpportunityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(OpenSalesOpportunityCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        Result productCheck = await SalesOpportunityCommandSupport.EnsureProductOrderableAsync(
            store,
            unitOfWork,
            catalog,
            request.CustomerId,
            request.ProductId,
            now,
            cancellationToken);
        if (productCheck.IsFailure)
        {
            return Result.Failure<Guid>(productCheck.Error);
        }

        Result<OpportunityType> type = SalesOpportunityCommandSupport.ParseOpportunityType(
            request.OpportunityType,
            OpportunityType.CrossSell);
        if (type.IsFailure)
        {
            return Result.Failure<Guid>(type.Error);
        }

        Result<SalesOpportunity> created = SalesOpportunity.Open(
            request.CustomerId,
            request.ProductId,
            request.Title,
            request.Score,
            now,
            request.StoreId,
            request.UserId,
            type.Value,
            request.Reason,
            request.MetadataJson,
            request.ExpiresAtUtc,
            request.Source);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddOpportunity(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record UpdateSalesOpportunityCommand(
    Guid Id,
    Guid CustomerId,
    Guid? ProductId,
    string Title,
    decimal Score,
    Guid? StoreId = null,
    Guid? UserId = null,
    string? Reason = null,
    string? Source = null,
    string? OpportunityType = null,
    string? MetadataJson = null,
    DateTime? ExpiresAtUtc = null) : ICommand;

internal sealed class UpdateSalesOpportunityCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<UpdateSalesOpportunityCommand>
{
    public async Task<Result> Handle(UpdateSalesOpportunityCommand request, CancellationToken cancellationToken)
    {
        SalesOpportunity? opportunity = await store.GetOpportunityAsync(request.Id, cancellationToken);
        if (opportunity is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result productCheck = await SalesOpportunityCommandSupport.EnsureProductOrderableAsync(
            store,
            unitOfWork,
            catalog,
            request.CustomerId,
            request.ProductId,
            clock.UtcNow,
            cancellationToken);
        if (productCheck.IsFailure)
        {
            return productCheck;
        }

        Result<OpportunityType> type = SalesOpportunityCommandSupport.ParseOpportunityType(
            request.OpportunityType,
            opportunity.OpportunityType);
        if (type.IsFailure)
        {
            return Result.Failure(type.Error);
        }

        Result updated = opportunity.Update(
            request.CustomerId,
            request.ProductId,
            request.Title,
            request.Score,
            request.StoreId,
            request.UserId,
            type.Value,
            request.Reason,
            request.MetadataJson,
            request.ExpiresAtUtc,
            request.Source);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record AcceptOpportunityCommand(Guid Id) : ICommand;
public sealed record DismissOpportunityCommand(Guid Id) : ICommand;

internal sealed class OpportunityTransitionHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<AcceptOpportunityCommand>, ICommandHandler<DismissOpportunityCommand>
{
    public Task<Result> Handle(AcceptOpportunityCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, opportunity => opportunity.Accept(), cancellationToken);

    public Task<Result> Handle(DismissOpportunityCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, opportunity => opportunity.Dismiss(), cancellationToken);

    private async Task<Result> Move(Guid id, Func<SalesOpportunity, Result> change, CancellationToken cancellationToken)
    {
        SalesOpportunity? opportunity = await store.GetOpportunityAsync(id, cancellationToken);
        if (opportunity is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = change(opportunity);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ProposeOfferCommand(
    Guid CustomerId,
    Guid ProductId,
    decimal Amount,
    Guid? PolicyId = null,
    Guid? StoreId = null,
    Guid? OpportunityId = null,
    decimal? ListPriceMinorUnits = null,
    decimal? DiscountPercent = null,
    int SuggestedQuantity = 1) : ICommand<Guid>;

internal sealed class ProposeOfferCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<ProposeOfferCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeOfferCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        if (request.ProductId != Guid.Empty)
        {
            IReadOnlySet<Guid> existing = await catalog.FindExistingProductIdsAsync([request.ProductId], cancellationToken);
            if (!existing.Contains(request.ProductId))
            {
                store.AddDecision(SalesDecision.Record(
                    SalesDecisionKind.Offer,
                    request.CustomerId,
                    request.ProductId,
                    SalesDecisionOutcome.Blocked,
                    "policy-blocked: product is not orderable",
                    now));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<Guid>(SalesAiErrors.ProductNotOrderable);
            }
        }

        IReadOnlyList<SalesPolicy> policies = await store.ListPoliciesAsync(cancellationToken);
        SalesPolicyRules rules = SalesPolicyEvaluator.Combine(policies, request.PolicyId);
        decimal discount = SalesPolicyEvaluator.DiscountPercent(request.ListPriceMinorUnits, request.Amount, request.DiscountPercent);
        Result discountOk = SalesPolicyEvaluator.DiscountAllowed(rules, discount);
        if (discountOk.IsFailure)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.Offer,
                request.CustomerId,
                request.ProductId,
                SalesDecisionOutcome.Blocked,
                discountOk.Error.Description,
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<Guid>(discountOk.Error);
        }

        DateTime dayStart = now.Date;
        int offersToday = await store.CountOffersForCustomerOnUtcDateAsync(
            request.CustomerId,
            dayStart,
            dayStart.AddDays(1),
            cancellationToken);
        Result capOk = SalesPolicyEvaluator.DailyCapAllowed(rules, offersToday);
        if (capOk.IsFailure)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.Offer,
                request.CustomerId,
                request.ProductId,
                SalesDecisionOutcome.Blocked,
                capOk.Error.Description,
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<Guid>(capOk.Error);
        }

        Result<PersonalizedOffer> created = PersonalizedOffer.Propose(request.CustomerId, request.ProductId, request.Amount, now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddOffer(created.Value);
        store.AddOfferEvent(PersonalizedOfferEvent.Record(created.Value.Id, OfferEventKind.Proposed, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record AcceptOfferCommand(Guid Id) : ICommand;
public sealed record ExpireOfferCommand(Guid Id) : ICommand;

internal sealed class OfferTransitionHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AcceptOfferCommand>, ICommandHandler<ExpireOfferCommand>
{
    public Task<Result> Handle(AcceptOfferCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, offer => offer.Accept(), OfferEventKind.Accepted, cancellationToken);

    public Task<Result> Handle(ExpireOfferCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, offer => offer.Expire(), OfferEventKind.Expired, cancellationToken);

    private async Task<Result> Move(Guid id, Func<PersonalizedOffer, Result> change, OfferEventKind kind, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = change(offer);
        if (changed.IsFailure)
        {
            return changed;
        }

        store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, kind, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record WriteBriefingCommand(Guid VisitorUserId, DateOnly BriefingDate, string Body) : ICommand<Guid>;

internal sealed class WriteBriefingCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<WriteBriefingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(WriteBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? existing = await store.GetBriefingAsync(request.VisitorUserId, request.BriefingDate, cancellationToken);
        if (existing is not null)
        {
            existing.Replace(request.Body);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<DailySalesBriefing> created = DailySalesBriefing.Write(request.VisitorUserId, request.BriefingDate, request.Body, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddBriefing(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record ScheduleVisitCommand(Guid VisitorUserId, Guid? CustomerId, DateTime StartsAtUtc, DateTime EndsAtUtc) : ICommand<Guid>;

internal sealed class ScheduleVisitCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ScheduleVisitCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ScheduleVisitCommand request, CancellationToken cancellationToken)
    {
        Result<VisitSlot> created = VisitSlot.Schedule(request.VisitorUserId, request.CustomerId, request.StartsAtUtc, request.EndsAtUtc);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddVisit(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record CompleteVisitCommand(Guid Id) : ICommand;
public sealed record CancelVisitCommand(Guid Id) : ICommand;

internal sealed class VisitTransitionHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<CompleteVisitCommand>, ICommandHandler<CancelVisitCommand>
{
    public Task<Result> Handle(CompleteVisitCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, visit => visit.Complete(), cancellationToken);

    public Task<Result> Handle(CancelVisitCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, visit => visit.Cancel(), cancellationToken);

    private async Task<Result> Move(Guid id, Func<VisitSlot, Result> change, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await store.GetVisitAsync(id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = change(visit);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record GetSalesRoiQuery : IQuery<SalesRoi>;

internal sealed class GetSalesRoiQueryHandler(ISalesAiRepository store) : IQueryHandler<GetSalesRoiQuery, SalesRoi>
{
    public async Task<Result<SalesRoi>> Handle(GetSalesRoiQuery request, CancellationToken cancellationToken) =>
        await store.GetRoiAsync(cancellationToken);
}

public sealed record ListedVisit(
    Guid Id,
    Guid VisitorUserId,
    Guid? CustomerId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string DraftLinesJson,
    string OutreachJson);
public sealed record ListVisitsQuery : IQuery<IReadOnlyList<ListedVisit>>;

internal sealed class ListVisitsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListVisitsQuery, IReadOnlyList<ListedVisit>>
{
    public async Task<Result<IReadOnlyList<ListedVisit>>> Handle(ListVisitsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<VisitSlot> rows = await store.ListVisitsAsync(cancellationToken);
        return rows.Select(item => new ListedVisit(
            item.Id,
            item.VisitorUserId,
            item.CustomerId,
            item.StartsAtUtc,
            item.EndsAtUtc,
            item.Status.ToString(),
            item.DraftLinesJson,
            item.OutreachJson)).ToArray();
    }
}

public sealed record RequestOfferApprovalCommand(Guid Id) : ICommand;
public sealed record ApproveOfferCommand(Guid Id) : ICommand;
public sealed record RejectOfferCommand(Guid Id) : ICommand;

internal sealed class OfferApprovalHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<RequestOfferApprovalCommand>,
      ICommandHandler<ApproveOfferCommand>,
      ICommandHandler<RejectOfferCommand>
{
    public Task<Result> Handle(RequestOfferApprovalCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, offer => offer.RequestManagerApproval(), null, cancellationToken);

    public Task<Result> Handle(ApproveOfferCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, offer => offer.ManagerApprove(), OfferEventKind.ManagerApproved, cancellationToken);

    public Task<Result> Handle(RejectOfferCommand request, CancellationToken cancellationToken) =>
        Move(request.Id, offer => offer.ManagerReject(), OfferEventKind.ManagerRejected, cancellationToken);

    private async Task<Result> Move(
        Guid id,
        Func<PersonalizedOffer, Result> change,
        OfferEventKind? kind,
        CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = change(offer);
        if (changed.IsFailure)
        {
            return changed;
        }

        if (kind is OfferEventKind eventKind)
        {
            store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, eventKind, clock.UtcNow));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record PublishBriefingCommand(Guid Id) : ICommand;
public sealed record UnpublishBriefingCommand(Guid Id) : ICommand;

internal sealed class BriefingPublishHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<PublishBriefingCommand>, ICommandHandler<UnpublishBriefingCommand>
{
    public Task<Result> Handle(PublishBriefingCommand request, CancellationToken cancellationToken) =>
        Set(request.Id, briefing => briefing.Publish(), cancellationToken);

    public Task<Result> Handle(UnpublishBriefingCommand request, CancellationToken cancellationToken) =>
        Set(request.Id, briefing => briefing.Unpublish(), cancellationToken);

    private async Task<Result> Set(Guid id, Action<DailySalesBriefing> change, CancellationToken cancellationToken)
    {
        DailySalesBriefing? briefing = await store.GetBriefingByIdAsync(id, cancellationToken);
        if (briefing is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        change(briefing);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record PrepareVisitDraftCommand(Guid Id, Guid? BriefingId) : ICommand;

internal sealed class PrepareVisitDraftCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog)
    : ICommandHandler<PrepareVisitDraftCommand>
{
    public async Task<Result> Handle(PrepareVisitDraftCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await store.GetVisitAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        var candidates = new List<(Guid ProductId, string Reason, string Source)>();
        if (request.BriefingId is Guid briefingId)
        {
            DailySalesBriefing? briefing = await store.GetBriefingByIdAsync(briefingId, cancellationToken);
            if (briefing is not null)
            {
                foreach (Guid productId in ParseIds(briefing.Body))
                {
                    candidates.Add((productId, "briefing", "briefing"));
                }

                foreach (Guid productId in ParseIds(briefing.MandatoryProductIdsJson))
                {
                    candidates.Add((productId, "mandatory", "briefing"));
                }

                foreach (Guid productId in ParseIds(briefing.PushProductIdsJson))
                {
                    candidates.Add((productId, "push", "briefing"));
                }
            }
        }

        if (visit.CustomerId is Guid customerId)
        {
            foreach (SalesOpportunity opportunity in await store.ListOpenOpportunitiesAsync(customerId, cancellationToken))
            {
                if (opportunity.ProductId is Guid productId)
                {
                    candidates.Add((productId, opportunity.Title, "opportunity"));
                }
            }
        }

        Guid[] productIds = [.. candidates.Select(item => item.ProductId).Distinct()];
        IReadOnlySet<Guid> orderable = await catalog.FindExistingProductIdsAsync(productIds, cancellationToken);
        var lines = new List<string>();
        foreach ((Guid productId, string reason, string source) in candidates.Where(item => orderable.Contains(item.ProductId)).Take(60))
        {
            lines.Add(System.Text.Json.JsonSerializer.Serialize(new
            {
                productId,
                quantity = 1,
                reason,
                source,
                listPriceMinorUnits = 0,
                orderable = true
            }));
        }

        string json = "[" + string.Join(',', lines) + "]";
        Result ready = visit.MarkDraftReady(json, clock.UtcNow);
        if (ready.IsFailure)
        {
            return ready;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static IEnumerable<Guid> ParseIds(string body)
    {
        body = body.Trim();
        if (!body.StartsWith('{') && !body.StartsWith('['))
        {
            yield break;
        }

        System.Text.Json.JsonDocument document;
        try
        {
            document = System.Text.Json.JsonDocument.Parse(body);
        }
        catch (System.Text.Json.JsonException)
        {
            yield break;
        }

        using (document)
        {
            if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (System.Text.Json.JsonElement item in document.RootElement.EnumerateArray())
                {
                    if (item.ValueKind == System.Text.Json.JsonValueKind.String
                        && Guid.TryParse(item.GetString(), out Guid arrayId)
                        && arrayId != Guid.Empty)
                    {
                        yield return arrayId;
                    }
                }

                yield break;
            }

            foreach (string name in new[] { "mandatoryProductIds", "pushProductIds" })
            {
                if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
                    && document.RootElement.TryGetProperty(name, out System.Text.Json.JsonElement array)
                    && array.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (System.Text.Json.JsonElement item in array.EnumerateArray())
                    {
                        if (item.ValueKind == System.Text.Json.JsonValueKind.String
                            && Guid.TryParse(item.GetString(), out Guid id)
                            && id != Guid.Empty)
                        {
                            yield return id;
                        }
                    }
                }
            }
        }
    }
}

public sealed record DispatchVisitOutreachCommand(Guid Id) : ICommand;

internal sealed class DispatchVisitOutreachCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IMarketingGateClient marketingGate,
    IVisitSmsClient sms) : ICommandHandler<DispatchVisitOutreachCommand>
{
    public async Task<Result> Handle(DispatchVisitOutreachCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await store.GetVisitAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        bool allowed = await marketingGate.CanSendVisitSmsAsync(visit.VisitorUserId, cancellationToken);
        if (!allowed)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.VisitOutreach,
                visit.CustomerId,
                null,
                SalesDecisionOutcome.Blocked,
                "consent or kill-switch blocked visit SMS",
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(SalesAiErrors.OutreachBlocked);
        }

        string idempotencyKey = visit.Id.ToString("D");
        bool queued = await sms.EnqueueAsync(
            visit.VisitorUserId,
            "Visit draft is ready.",
            idempotencyKey,
            cancellationToken);
        string outreachJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            template = "visit_ready",
            status = queued ? "queued" : "failed",
            channel = "sms",
            idempotencyKey
        });
        if (!queued)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.VisitOutreach,
                visit.CustomerId,
                null,
                SalesDecisionOutcome.Blocked,
                "notification enqueue failed",
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(SalesAiErrors.OutreachBlocked);
        }

        Result notified = visit.MarkNotified(outreachJson, now);
        if (notified.IsFailure)
        {
            return notified;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ListedPolicy(Guid Id, string Name, string RuleJson, bool IsActive);
public sealed record ListPoliciesQuery : IQuery<IReadOnlyList<ListedPolicy>>;

internal sealed class ListPoliciesQueryHandler(ISalesAiRepository store) : IQueryHandler<ListPoliciesQuery, IReadOnlyList<ListedPolicy>>
{
    public async Task<Result<IReadOnlyList<ListedPolicy>>> Handle(ListPoliciesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesPolicy> rows = await store.ListPoliciesAsync(cancellationToken);
        return rows.Select(item => new ListedPolicy(item.Id, item.Name, item.RuleJson, item.IsActive)).ToArray();
    }
}

public sealed record ListedOpportunity(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    Guid? ProductId,
    string Title,
    string OpportunityType,
    decimal Score,
    string Status,
    DateTime DetectedAtUtc);
public sealed record ListOpportunitiesQuery : IQuery<IReadOnlyList<ListedOpportunity>>;

internal sealed class ListOpportunitiesQueryHandler(ISalesAiRepository store)
    : IQueryHandler<ListOpportunitiesQuery, IReadOnlyList<ListedOpportunity>>
{
    public async Task<Result<IReadOnlyList<ListedOpportunity>>> Handle(ListOpportunitiesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesOpportunity> rows = await store.ListOpportunitiesAsync(cancellationToken);
        return rows.Select(item => new ListedOpportunity(
            item.Id,
            item.CustomerId,
            item.StoreId,
            item.ProductId,
            item.Title,
            item.OpportunityType.ToString(),
            item.Score,
            item.Status.ToString(),
            item.DetectedAtUtc)).ToArray();
    }
}

public sealed record ListedOffer(Guid Id, Guid CustomerId, Guid ProductId, decimal Amount, string Status, string ApprovalStatus);
public sealed record ListOffersQuery : IQuery<IReadOnlyList<ListedOffer>>;

internal sealed class ListOffersQueryHandler(ISalesAiRepository store) : IQueryHandler<ListOffersQuery, IReadOnlyList<ListedOffer>>
{
    public async Task<Result<IReadOnlyList<ListedOffer>>> Handle(ListOffersQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PersonalizedOffer> rows = await store.ListOffersAsync(cancellationToken);
        return rows.Select(item => new ListedOffer(item.Id, item.CustomerId, item.ProductId, item.Amount, item.Status.ToString(), item.ApprovalStatus.ToString())).ToArray();
    }
}

public sealed record ListedOfferEvent(Guid Id, Guid OfferId, string Kind, DateTime OccurredAtUtc);
public sealed record ListOfferEventsQuery : IQuery<IReadOnlyList<ListedOfferEvent>>;

internal sealed class ListOfferEventsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListOfferEventsQuery, IReadOnlyList<ListedOfferEvent>>
{
    public async Task<Result<IReadOnlyList<ListedOfferEvent>>> Handle(ListOfferEventsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PersonalizedOfferEvent> rows = await store.ListOfferEventsAsync(cancellationToken);
        return rows.Select(item => new ListedOfferEvent(item.Id, item.OfferId, item.Kind.ToString(), item.OccurredAtUtc)).ToArray();
    }
}

public sealed record ListedBriefing(Guid Id, Guid VisitorUserId, DateOnly BriefingDate, bool IsPublished);
public sealed record ListBriefingsQuery : IQuery<IReadOnlyList<ListedBriefing>>;

public sealed record ListedDecision(
    Guid Id,
    string Kind,
    Guid? CustomerId,
    Guid? ProductId,
    string Outcome,
    string Reason,
    DateTime OccurredAtUtc);
public sealed record ListDecisionsQuery : IQuery<IReadOnlyList<ListedDecision>>;

internal sealed class ListDecisionsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListDecisionsQuery, IReadOnlyList<ListedDecision>>
{
    public async Task<Result<IReadOnlyList<ListedDecision>>> Handle(ListDecisionsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesDecision> rows = await store.ListDecisionsAsync(cancellationToken);
        return rows.Select(item => new ListedDecision(
            item.Id,
            item.Kind.ToString(),
            item.CustomerId,
            item.ProductId,
            item.Outcome.ToString(),
            item.Reason,
            item.OccurredAtUtc)).ToArray();
    }
}

internal sealed class ListBriefingsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListBriefingsQuery, IReadOnlyList<ListedBriefing>>
{
    public async Task<Result<IReadOnlyList<ListedBriefing>>> Handle(ListBriefingsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<DailySalesBriefing> rows = await store.ListBriefingsAsync(cancellationToken);
        return rows.Select(item => new ListedBriefing(item.Id, item.VisitorUserId, item.BriefingDate, item.IsPublished)).ToArray();
    }
}

file static class SalesOpportunityCommandSupport
{
    public static Result<OpportunityType> ParseOpportunityType(string? value, OpportunityType fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out OpportunityType type) && Enum.IsDefined(type)
            ? type
            : Result.Failure<OpportunityType>(SalesAiErrors.Invalid);
    }

    public static async Task<Result> EnsureProductOrderableAsync(
        ISalesAiRepository store,
        IUnitOfWork unitOfWork,
        ICatalogProductClient catalog,
        Guid customerId,
        Guid? productId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (productId is not Guid id || id == Guid.Empty)
        {
            return Result.Success();
        }

        IReadOnlySet<Guid> existing = await catalog.FindExistingProductIdsAsync([id], cancellationToken);
        if (existing.Contains(id))
        {
            return Result.Success();
        }

        store.AddDecision(SalesDecision.Record(
            SalesDecisionKind.Opportunity,
            customerId,
            id,
            SalesDecisionOutcome.Blocked,
            "policy-blocked: product is not orderable",
            now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Failure(SalesAiErrors.ProductNotOrderable);
    }
}
