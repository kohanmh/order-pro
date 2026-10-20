using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries;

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

        ConsentRecord? consent = await store.LatestConsentAsync(
            request.UserId,
            destination,
            request.Channel,
            ConsentPurpose.Marketing,
            cancellationToken);
        if (consent is null || consent.Decision != ConsentDecision.Granted)
        {
            return new SendGate(false, "consent");
        }

        return new SendGate(true, "allowed");
    }
}

public sealed record ListedKillSwitch(string Scope, bool IsBlocked, DateTime UpdatedAtUtc);
public sealed record ListKillSwitchesQuery : IQuery<IReadOnlyList<ListedKillSwitch>>;

internal sealed class ListKillSwitchesQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListKillSwitchesQuery, IReadOnlyList<ListedKillSwitch>>
{
    public async Task<Result<IReadOnlyList<ListedKillSwitch>>> Handle(ListKillSwitchesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitch> rows = await store.GetKillSwitchesAsync(cancellationToken);
        return rows.Select(item => new ListedKillSwitch(item.Scope.ToString(), item.IsBlocked, item.UpdatedAtUtc)).ToArray();
    }
}
