using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.EvaluateSendGate;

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
