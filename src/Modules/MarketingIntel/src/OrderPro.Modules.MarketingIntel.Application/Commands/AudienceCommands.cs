using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Commands;

public sealed record TrackCustomerEventCommand(
    string Name,
    Guid? CustomerId,
    Guid? UserId,
    string? PayloadJson,
    string? EventKey = null) : ICommand<Guid>;

internal sealed class TrackCustomerEventCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOutboundWebhookDispatcher webhooks)
    : ICommandHandler<TrackCustomerEventCommand, Guid>
{
    public async Task<Result<Guid>> Handle(TrackCustomerEventCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        string? eventKey = string.IsNullOrWhiteSpace(request.EventKey) ? null : request.EventKey.Trim();
        if (eventKey is not null)
        {
            CustomerEvent? existing = await store.FindEventByKeyAsync(eventKey, cancellationToken);
            if (existing is not null)
            {
                return existing.Id;
            }
        }

        var tracked = CustomerEvent.Track(
            request.Name,
            request.CustomerId,
            request.UserId,
            request.PayloadJson,
            clock.UtcNow,
            eventKey);
        store.AddEvent(tracked);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await webhooks.DispatchAsync(
            tracked.Name,
            $$"""{"id":"{{tracked.Id:D}}","name":"{{tracked.Name}}"}""",
            cancellationToken);
        return tracked.Id;
    }
}

public sealed record RecordConsentCommand(Guid? UserId, string? Destination, IntelChannel Channel, ConsentDecision Decision) : ICommand<Guid>;

internal sealed class RecordConsentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<RecordConsentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordConsentCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId is null && string.IsNullOrWhiteSpace(request.Destination))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        var consent = ConsentRecord.Record(request.UserId, request.Destination, request.Channel, request.Decision, clock.UtcNow);
        store.AddConsent(consent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return consent.Id;
    }
}

public sealed record SetKillSwitchCommand(KillScope Scope, bool Blocked) : ICommand;

internal sealed class SetKillSwitchCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<SetKillSwitchCommand>
{
    public async Task<Result> Handle(SetKillSwitchCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        KillSwitch? existing = await store.GetKillSwitchAsync(request.Scope, cancellationToken);
        if (existing is null)
        {
            store.AddKillSwitch(KillSwitch.Create(request.Scope, request.Blocked, now));
        }
        else
        {
            existing.Set(request.Blocked, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record EvaluateSendGateQuery(Guid? UserId, string? Destination, IntelChannel Channel) : IQuery<SendGate>;

internal sealed class EvaluateSendGateQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<EvaluateSendGateQuery, SendGate>
{
    public async Task<Result<SendGate>> Handle(EvaluateSendGateQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitch> switches = await store.GetKillSwitchesAsync(cancellationToken);
        if (KillSwitch.Blocks(request.Channel, switches))
        {
            return new SendGate(false, "kill-switch");
        }

        string destination = request.Destination ?? string.Empty;
        if (await store.IsBlacklistedAsync(request.UserId, destination, cancellationToken))
        {
            return new SendGate(false, "blacklist");
        }

        ConsentRecord? consent = await store.LatestConsentAsync(request.UserId, destination, request.Channel, cancellationToken);
        if (consent is null || consent.Decision != ConsentDecision.Granted)
        {
            return new SendGate(false, "consent");
        }

        return new SendGate(true, "allowed");
    }
}
