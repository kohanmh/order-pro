using OrderPro.Modules.MarketingIntel.Application.KillSwitches.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;
using OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.EvaluateSendGate;

internal sealed class EvaluateSendGateQueryHandler(IKillSwitchesQueryRepository switchesQuery,
    IBlacklistQueryRepository blacklist,
    IConsentsQueryRepository consents)
    : IQueryHandler<EvaluateSendGateQuery, SendGate>
{
    public async Task<Result<SendGate>> Handle(EvaluateSendGateQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitchState> switches = await switchesQuery.GetKillSwitchesAsync(cancellationToken);
        if (KillSwitch.Blocks(request.Channel, switches.Select(item => (item.Scope, item.IsBlocked))))
        {
            return new SendGate(false, "kill-switch");
        }

        string destination = request.Destination ?? string.Empty;
        if (await blacklist.IsBlacklistedAsync(request.UserId, destination, cancellationToken))
        {
            return new SendGate(false, "blacklist");
        }

        string? decision = await consents.GetLatestDecisionAsync(
            request.UserId,
            destination,
            request.Channel,
            ConsentPurpose.Marketing,
            cancellationToken);
        if (!string.Equals(decision, nameof(ConsentDecision.Granted), StringComparison.OrdinalIgnoreCase))
        {
            return new SendGate(false, "consent");
        }

        return new SendGate(true, "allowed");
    }
}
