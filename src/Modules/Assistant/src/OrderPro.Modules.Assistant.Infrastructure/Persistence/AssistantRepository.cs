using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Persistence;

internal sealed class AssistantRepository(AssistantDbContext db) : IAssistantRepository
{
    public void AddConversation(Conversation conversation) => db.Conversations.Add(conversation);

    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
        db.Conversations.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<Conversation?> GetOpenConversationAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken) =>
        db.Conversations.FirstOrDefaultAsync(
            item => item.UserId == userId
                && item.CustomerId == customerId
                && item.StoreId == storeId
                && item.Status == ConversationStatus.Open,
            cancellationToken);

    public void AddMessage(ConversationMessage message) => db.Messages.Add(message);

    public void AddTurn(AgentTurn turn) => db.Turns.Add(turn);

    public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) =>
        db.Turns.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<AgentTurn?> GetTurnByRequestIdAsync(
        Guid conversationId,
        string requestId,
        CancellationToken cancellationToken) =>
        db.Turns.FirstOrDefaultAsync(
            item => item.ConversationId == conversationId && item.RequestId == requestId,
            cancellationToken);

    public void AddMemory(CustomerMemory memory) => db.Memories.Add(memory);

    public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) =>
        db.Memories.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Memories
            .Where(item => item.CustomerId == customerId
                && item.StoreId == storeId
                && item.Status == MemoryStatus.Confirmed
                && (item.ExpiresAtUtc == null || item.ExpiresAtUtc > now))
            .OrderByDescending(item => item.UpdatedAtUtc)
            .Take(Math.Clamp(limit, 1, 50))
            .ToListAsync(cancellationToken);

    public void AddCheckoutPreview(CheckoutPreview preview) => db.CheckoutPreviews.Add(preview);

    public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) =>
        db.CheckoutPreviews.FirstOrDefaultAsync(item => item.Token == token, cancellationToken);

    public async Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
        int page,
        int pageSize,
        Guid? userId,
        Guid? customerId,
        Guid? storeId,
        ConversationStatus? status,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<Conversation> query = db.Conversations.AsQueryable();
        if (userId is Guid uid)
        {
            query = query.Where(item => item.UserId == uid);
        }

        if (customerId is Guid cid)
        {
            query = query.Where(item => item.CustomerId == cid);
        }

        if (storeId is Guid sid)
        {
            query = query.Where(item => item.StoreId == sid);
        }

        if (status is ConversationStatus st)
        {
            query = query.Where(item => item.Status == st);
        }

        int total = await query.CountAsync(cancellationToken);
        IReadOnlyList<Conversation> items = await query
            .OrderByDescending(item => item.UpdatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
        int page,
        int pageSize,
        Guid? customerId,
        Guid? storeId,
        MemoryStatus? status,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<CustomerMemory> query = db.Memories.AsQueryable();
        if (customerId is Guid cid)
        {
            query = query.Where(item => item.CustomerId == cid);
        }

        if (storeId is Guid sid)
        {
            query = query.Where(item => item.StoreId == sid);
        }

        if (status is MemoryStatus st)
        {
            query = query.Where(item => item.Status == st);
        }

        int total = await query.CountAsync(cancellationToken);
        IReadOnlyList<CustomerMemory> items = await query
            .OrderByDescending(item => item.UpdatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        TurnStatus? status,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<AgentTurn> query = db.Turns.AsQueryable();
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        if (status is TurnStatus st)
        {
            query = query.Where(item => item.Status == st);
        }

        int total = await query.CountAsync(cancellationToken);
        IReadOnlyList<AgentTurn> items = await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        MessageRole? role,
        string? toolName,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<ConversationMessage> query = db.Messages.AsQueryable();
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        if (role is MessageRole messageRole)
        {
            query = query.Where(item => item.Role == messageRole);
        }

        if (!string.IsNullOrWhiteSpace(toolName))
        {
            string name = toolName.Trim();
            query = query.Where(item => item.ToolName == name);
        }

        int total = await query.CountAsync(cancellationToken);
        IReadOnlyList<ConversationMessage> items = await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
        Guid conversationId,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Messages
            .Where(item => item.ConversationId == conversationId)
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(
        DateTime olderThanUtc,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Turns
            .Where(item => item.Status == TurnStatus.Running && item.CreatedAtUtc < olderThanUtc)
            .OrderBy(item => item.CreatedAtUtc)
            .Take(Math.Clamp(limit, 1, 200))
            .ToListAsync(cancellationToken);

    public async Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<Conversation> rows = await db.Conversations
            .Where(item => item.Status == ConversationStatus.Closed && item.UpdatedAtUtc < olderThanUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        var ids = rows.Select(item => item.Id).ToList();
        db.Messages.RemoveRange(db.Messages.Where(item => ids.Contains(item.ConversationId)));
        db.Turns.RemoveRange(db.Turns.Where(item => ids.Contains(item.ConversationId)));
        db.Conversations.RemoveRange(rows);
        return rows.Count;
    }

    public async Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<CustomerMemory> rows = await db.Memories
            .Where(item => item.Status == MemoryStatus.Rejected && item.UpdatedAtUtc < olderThanUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        // Soft-reject is retained for audit; only expired soft-rejects beyond retention are hard-deleted.
        db.Memories.RemoveRange(rows);
        return rows.Count;
    }

    private static (int Page, int PageSize) Clamp(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
