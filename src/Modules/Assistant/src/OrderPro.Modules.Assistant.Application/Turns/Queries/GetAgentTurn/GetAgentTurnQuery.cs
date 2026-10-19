using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;

public sealed record GetAgentTurnQuery(Guid Id, Guid UserId) : IQuery<AgentTurnStatusResponse>;
