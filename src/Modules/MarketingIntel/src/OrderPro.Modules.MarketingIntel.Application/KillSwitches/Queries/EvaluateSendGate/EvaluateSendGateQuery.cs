using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.EvaluateSendGate;

public sealed record EvaluateSendGateQuery(Guid? UserId, string? Destination, IntelChannel Channel) : IQuery<SendGate>;
