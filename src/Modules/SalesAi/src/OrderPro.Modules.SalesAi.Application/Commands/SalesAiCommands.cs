using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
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

public sealed record OpenSalesOpportunityCommand(Guid CustomerId, Guid? ProductId, string Title, decimal Score) : ICommand<Guid>;

internal sealed class OpenSalesOpportunityCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<OpenSalesOpportunityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(OpenSalesOpportunityCommand request, CancellationToken cancellationToken)
    {
        Result<SalesOpportunity> created = SalesOpportunity.Open(request.CustomerId, request.ProductId, request.Title, request.Score, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddOpportunity(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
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

public sealed record ProposeOfferCommand(Guid CustomerId, Guid ProductId, decimal Amount) : ICommand<Guid>;

internal sealed class ProposeOfferCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ProposeOfferCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeOfferCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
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

public sealed record ListedVisit(Guid Id, Guid VisitorUserId, Guid? CustomerId, DateTime StartsAtUtc, DateTime EndsAtUtc, string Status);
public sealed record ListVisitsQuery : IQuery<IReadOnlyList<ListedVisit>>;

internal sealed class ListVisitsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListVisitsQuery, IReadOnlyList<ListedVisit>>
{
    public async Task<Result<IReadOnlyList<ListedVisit>>> Handle(ListVisitsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<VisitSlot> rows = await store.ListVisitsAsync(cancellationToken);
        return rows.Select(item => new ListedVisit(item.Id, item.VisitorUserId, item.CustomerId, item.StartsAtUtc, item.EndsAtUtc, item.Status.ToString())).ToArray();
    }
}
