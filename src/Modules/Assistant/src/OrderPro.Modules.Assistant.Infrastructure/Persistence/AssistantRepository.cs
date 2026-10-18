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
        _ = storeId;
        IQueryable<Conversation> query = db.Conversations.FromSqlRaw(
            """
            SELECT
                c.[Id],
                c.[UserId],
                ISNULL(c.[CustomerId], '00000000-0000-0000-0000-000000000000') AS [CustomerId],
                CAST('00000000-0000-0000-0000-000000000000' AS uniqueidentifier) AS [StoreId],
                c.[Status],
                CAST(NULL AS nvarchar(max)) AS [Summary],
                CAST(NULL AS uniqueidentifier) AS [SummaryThroughMessageId],
                CAST(NULL AS uniqueidentifier) AS [ProcessingToken],
                CAST(NULL AS datetime2) AS [ProcessingStartedAtUtc],
                c.[CreatedAtUtc],
                c.[UpdatedAtUtc]
            FROM [assistant].[Conversations] AS c
            """);
        if (userId is Guid uid)
        {
            query = query.Where(item => item.UserId == uid);
        }

        if (customerId is Guid cid)
        {
            query = query.Where(item => item.CustomerId == cid);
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
        _ = (customerId, storeId);
        IQueryable<CustomerMemory> query = db.Memories.FromSqlRaw(
            """
            SELECT
                m.[Id],
                m.[UserId],
                m.[Content],
                m.[Status],
                m.[CreatedAtUtc],
                m.[UpdatedAtUtc],
                CAST('00000000-0000-0000-0000-000000000000' AS uniqueidentifier) AS [CustomerId],
                CAST('00000000-0000-0000-0000-000000000000' AS uniqueidentifier) AS [StoreId],
                N'PreferredBrand' AS [Category],
                N'' AS [ValueHash],
                CAST(NULL AS uniqueidentifier) AS [SourceTurnId],
                CAST(NULL AS uniqueidentifier) AS [ProposedByUserId],
                CAST(NULL AS uniqueidentifier) AS [ConfirmedByUserId],
                CAST(NULL AS uniqueidentifier) AS [RejectedByUserId],
                CAST(NULL AS datetime2) AS [ConfirmedAtUtc],
                CAST(NULL AS datetime2) AS [RejectedAtUtc],
                CAST(NULL AS datetime2) AS [ExpiresAtUtc]
            FROM [assistant].[CustomerMemories] AS m
            """);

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
        IQueryable<AgentTurn> query = db.Turns.FromSqlRaw(
            """
            SELECT
                t.[Id],
                t.[ConversationId],
                t.[Status],
                t.[UserText],
                t.[AssistantText],
                t.[CreatedAtUtc],
                t.[CompletedAtUtc],
                CONVERT(nvarchar(64), REPLACE(CONVERT(nvarchar(36), t.[Id]), '-', '')) AS [RequestId],
                N'' AS [RequestFingerprint],
                CAST(NULL AS uniqueidentifier) AS [ProcessingToken],
                CAST(NULL AS nvarchar(64)) AS [ErrorCode],
                CAST(NULL AS nvarchar(2000)) AS [ErrorMessage],
                CAST(NULL AS int) AS [ErrorStatus],
                CAST(NULL AS int) AS [RetryAfterSeconds]
            FROM [assistant].[AgentTurns] AS t
            """);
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
        _ = toolName;
        IQueryable<ConversationMessage> query = db.Messages.FromSqlRaw(
            """
            SELECT
                m.[Id],
                m.[ConversationId],
                m.[Role],
                m.[Body],
                m.[CreatedAtUtc],
                CAST(NULL AS uniqueidentifier) AS [TurnId],
                CAST(NULL AS nvarchar(128)) AS [ToolCallId],
                CAST(NULL AS nvarchar(128)) AS [ToolName],
                CAST(NULL AS nvarchar(max)) AS [ToolArgumentsJson],
                CAST(NULL AS nvarchar(max)) AS [ToolResultJson]
            FROM [assistant].[Messages] AS m
            """);
        if (conversationId is Guid id)
        {
            query = query.Where(item => item.ConversationId == id);
        }

        if (role is MessageRole messageRole)
        {
            query = query.Where(item => item.Role == messageRole);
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

    public async Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(
        DateTime olderThanUtc,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Conversations
            .Where(item => item.ProcessingToken != null && item.ProcessingStartedAtUtc != null && item.ProcessingStartedAtUtc < olderThanUtc)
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

        // Soft-reject is retained for audit; only expired soft-rejects beyond retention are hard-deleted.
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

    private static (int Page, int PageSize) Clamp(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
