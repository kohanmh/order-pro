using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;

namespace OrderPro.Modules.Assistant.Infrastructure.Messages.Queries;

internal sealed class ConversationMessageQueryRepository(IDapperQueryExecutor<AssistantQueryModule> executor) : IConversationMessageQueryRepository
{
    public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
        Guid conversationId,
        int limit,
        CancellationToken cancellationToken) =>
        executor.QueryAsync<ConversationMessage>(QueryConsistency.Strong, "Assistant.ListMessagesForConversationAsync", "SELECT Id, ConversationId, TurnId, Role, Body, ToolCallId, ToolName, ToolArgumentsJson, ToolResultJson, CreatedAtUtc FROM [assistant].Messages WHERE ConversationId=@conversationId ORDER BY CreatedAtUtc,Id OFFSET 0 ROWS FETCH NEXT @Limit ROWS ONLY;", new { conversationId, Limit=Math.Clamp(limit,1,500) }, cancellationToken);

    public async Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        MessageRole? role,
        string? toolName,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        const string sql = """
            SELECT COUNT(*) FROM [assistant].Messages AS c WHERE (@conversationId IS NULL OR c.ConversationId=@conversationId) AND (@Role IS NULL OR c.Role=@Role) AND (@ToolName IS NULL OR c.ToolName=@ToolName) AND (@Term=N'' OR CHARINDEX(@Term,c.Body)>0 OR CHARINDEX(@Term,c.Role)>0 OR CHARINDEX(@Term,c.ToolName)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.ConversationId))>0 OR EXISTS (SELECT 1 FROM [assistant].Conversations AS conversation WHERE conversation.Id=c.ConversationId AND CHARINDEX(@Term,conversation.Title)>0));
            SELECT c.Id, c.ConversationId, c.TurnId, c.Role, c.Body, c.ToolCallId, c.ToolName, c.ToolArgumentsJson, c.ToolResultJson, c.CreatedAtUtc FROM [assistant].Messages AS c WHERE (@conversationId IS NULL OR c.ConversationId=@conversationId) AND (@Role IS NULL OR c.Role=@Role) AND (@ToolName IS NULL OR c.ToolName=@ToolName) AND (@Term=N'' OR CHARINDEX(@Term,c.Body)>0 OR CHARINDEX(@Term,c.Role)>0 OR CHARINDEX(@Term,c.ToolName)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.ConversationId))>0 OR EXISTS (SELECT 1 FROM [assistant].Conversations AS conversation WHERE conversation.Id=c.ConversationId AND CHARINDEX(@Term,conversation.Title)>0)) ORDER BY c.CreatedAtUtc DESC,c.Id DESC OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
            """;
        (int total, IReadOnlyList<ConversationMessage> items) = await executor.QueryPageAsync<ConversationMessage>(QueryConsistency.Eventual, "Assistant.SearchMessagesAsync", sql, new { conversationId, Role=role?.ToString(), ToolName=string.IsNullOrWhiteSpace(toolName)?null:toolName, Term=(searchTerm ?? string.Empty).Trim(), Offset=(safePage-1)*safeSize, Limit=safeSize }, cancellationToken);
        return (items, total);
    }
}
