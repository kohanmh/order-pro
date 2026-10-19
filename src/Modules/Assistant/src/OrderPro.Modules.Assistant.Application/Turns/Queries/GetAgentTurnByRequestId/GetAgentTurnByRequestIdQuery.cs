using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurnByRequestId;

public sealed record GetAgentTurnByRequestIdQuery(Guid UserId, Guid ConversationId, string RequestId)
    : IQuery<AgentTurnStatusResponse>;
