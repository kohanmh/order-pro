using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Persistence;

internal sealed class AssistantRepository(AssistantDbContext db) : IAssistantRepository
{
    public void AddConversation(Conversation conversation) => db.Conversations.Add(conversation);

    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
        db.Conversations.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Conversations
            .Where(item => ids.Contains(item.Id))
            .ToListAsync(cancellationToken);
    }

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

    public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) =>
        db.Turns
            .Where(item => item.ConversationId == conversationId && item.Status == TurnStatus.Running)
            .OrderByDescending(item => item.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public void AddMemory(CustomerMemory memory) => db.Memories.Add(memory);

    public void RemoveMemory(CustomerMemory memory) => db.Memories.Remove(memory);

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

    public async Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        CancellationToken cancellationToken) =>
        await db.Memories
            .Where(item => item.CustomerId == customerId
                && item.StoreId == storeId
                && item.Status != MemoryStatus.Rejected
                && (item.ExpiresAtUtc == null || item.ExpiresAtUtc > now))
            .OrderBy(item => item.Status)
            .ThenByDescending(item => item.UpdatedAtUtc)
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
        string? searchTerm,
        IReadOnlyCollection<Guid> matchedCustomerIds,
        IReadOnlyCollection<Guid> matchedUserIds,
        IReadOnlyCollection<Guid> matchedStoreIds,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<Conversation> query = db.Conversations;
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

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 0)
        {
            Guid[] customerIds = [.. matchedCustomerIds];
            Guid[] userIds = [.. matchedUserIds];
            Guid[] storeIds = [.. matchedStoreIds];
            query = query.Where(item =>
                item.Title.Contains(term)
                || item.Id.ToString().Contains(term)
                || item.CustomerId.ToString().Contains(term)
                || item.UserId.ToString().Contains(term)
                || item.StoreId.ToString().Contains(term)
                || customerIds.Contains(item.CustomerId)
                || userIds.Contains(item.UserId)
                || storeIds.Contains(item.StoreId));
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
        string? searchTerm,
        IReadOnlyCollection<Guid> matchedCustomerIds,
        IReadOnlyCollection<Guid> matchedStoreIds,
        IReadOnlyCollection<Guid> matchedUserIds,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<CustomerMemory> query = db.Memories;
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

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 0)
        {
            Guid[] customerIds = [.. matchedCustomerIds];
            Guid[] storeIds = [.. matchedStoreIds];
            Guid[] userIds = [.. matchedUserIds];
            query = query.Where(item =>
                item.Content.Contains(term)
                || item.Category.ToString().Contains(term)
                || item.Status.ToString().Contains(term)
                || item.Id.ToString().Contains(term)
                || item.CustomerId.ToString().Contains(term)
                || item.StoreId.ToString().Contains(term)
                || item.UserId.ToString().Contains(term)
                || customerIds.Contains(item.CustomerId)
                || storeIds.Contains(item.StoreId)
                || userIds.Contains(item.UserId));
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
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<AgentTurn> query = db.Turns;
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        if (status is TurnStatus st)
        {
            query = query.Where(item => item.Status == st);
        }

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 0)
        {
            query = Guid.TryParse(term, out Guid parsedId)
                ? query.Where(item => item.Id == parsedId || item.ConversationId == parsedId)
                : query.Where(item =>
                    item.RequestId.Contains(term)
                    || item.UserText.Contains(term)
                    || (item.AssistantText != null && item.AssistantText.Contains(term))
                    || (item.ErrorCode != null && item.ErrorCode.Contains(term))
                    || (item.ErrorMessage != null && item.ErrorMessage.Contains(term)));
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
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        IQueryable<ConversationMessage> query = db.Messages;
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
            query = query.Where(item => item.ToolName == toolName);
        }

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 0)
        {
            query = query.Where(item =>
                item.Body.Contains(term)
                || item.Role.ToString().Contains(term)
                || (item.ToolName != null && item.ToolName.Contains(term))
                || item.Id.ToString().Contains(term)
                || item.ConversationId.ToString().Contains(term)
                || db.Conversations.Any(conversation =>
                    conversation.Id == item.ConversationId && conversation.Title.Contains(term)));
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

    public async Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken) =>
        await db.Turns
            .Where(item => item.ConversationId == conversationId)
            .OrderByDescending(item => item.CreatedAtUtc)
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

    public async Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(
        DateTime olderThanUtc,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Conversations
            .Where(item => item.ProcessingStartedAtUtc != null && item.ProcessingStartedAtUtc < olderThanUtc)
            .OrderBy(item => item.ProcessingStartedAtUtc)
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

        db.Memories.RemoveRange(rows);
        return rows.Count;
    }

    public async Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<ConversationMessage> rows = await db.Messages
            .Where(item => item.Role == MessageRole.Tool && item.CreatedAtUtc < olderThanUtc)
            .Take(500)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        db.Messages.RemoveRange(rows);
        return rows.Count;
    }

    private static (int Page, int PageSize) Clamp(int page, int pageSize)
    {
        (int normalizedPage, int normalizedSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        return (normalizedPage, normalizedSize);
    }
}
