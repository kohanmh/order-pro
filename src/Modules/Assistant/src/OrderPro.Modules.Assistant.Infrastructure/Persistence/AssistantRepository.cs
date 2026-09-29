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

    public async Task<IReadOnlyList<Conversation>> ListConversationsAsync(CancellationToken cancellationToken) =>
        await db.Conversations.OrderByDescending(item => item.UpdatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerMemory>> ListMemoriesAsync(CancellationToken cancellationToken) =>
        await db.Memories.OrderByDescending(item => item.UpdatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AgentTurn>> ListTurnsAsync(Guid? conversationId, CancellationToken cancellationToken)
    {
        IQueryable<AgentTurn> query = db.Turns.AsQueryable();
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        return await query.OrderByDescending(item => item.CreatedAtUtc).Take(200).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConversationMessage>> ListMessagesAsync(Guid? conversationId, CancellationToken cancellationToken)
    {
        IQueryable<ConversationMessage> query = db.Messages.AsQueryable();
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        return await query.OrderByDescending(item => item.CreatedAtUtc).Take(200).ToListAsync(cancellationToken);
    }
}
