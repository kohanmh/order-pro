using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Persistence;

internal sealed class AssistantRepository(AssistantDbContext db) : IAssistantRepository
{
    public void AddConversation(Conversation conversation) => db.Conversations.Add(conversation);

    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
        db.Conversations.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<Conversation?> GetOpenConversationAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Conversations
            .Where(item => item.UserId == userId && item.Status == ConversationStatus.Open)
            .OrderByDescending(item => item.UpdatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public void AddMessage(ConversationMessage message) => db.Messages.Add(message);

    public void AddTurn(AgentTurn turn) => db.Turns.Add(turn);

    public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) =>
        db.Turns.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddMemory(CustomerMemory memory) => db.Memories.Add(memory);

    public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) =>
        db.Memories.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveMemory(CustomerMemory memory) => db.Memories.Remove(memory);
}
