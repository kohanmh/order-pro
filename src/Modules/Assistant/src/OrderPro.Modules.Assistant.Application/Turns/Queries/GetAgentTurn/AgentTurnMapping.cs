using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;

internal static class AgentTurnMapping
{
    public static AgentTurnStatusResponse Map(AgentTurn turn) =>
        new(
            turn.Id,
            turn.ConversationId,
            turn.Status.ToString(),
            turn.RequestId,
            turn.AssistantText,
            turn.ErrorCode,
            turn.ErrorMessage,
            turn.RetryAfterSeconds,
            turn.CreatedAtUtc,
            turn.UpdatedAtUtc,
            turn.BusinessAction,
            turn.ProviderTrace);
}
