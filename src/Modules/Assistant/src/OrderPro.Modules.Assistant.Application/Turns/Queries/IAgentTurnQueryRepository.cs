using OrderPro.BuildingBlocks.Application.Data;

using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries;

public interface IAgentTurnQueryRepository : IQueryRepository
{
    Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken);
    Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        TurnStatus? status,
        string? searchTerm,
        CancellationToken cancellationToken);
}
