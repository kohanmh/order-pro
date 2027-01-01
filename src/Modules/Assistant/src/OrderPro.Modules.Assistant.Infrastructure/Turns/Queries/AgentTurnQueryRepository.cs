using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;

namespace OrderPro.Modules.Assistant.Infrastructure.Turns.Queries;

internal sealed class AgentTurnQueryRepository(IDapperQueryExecutor<AssistantQueryModule> executor) : IAgentTurnQueryRepository
{
    public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<AgentTurn>(QueryConsistency.Strong, "Assistant.GetTurnAsync", "SELECT Id, ConversationId, RequestId, RequestFingerprint, Status, BusinessAction, UserText, AssistantText, ProcessingToken, ErrorCode, ErrorMessage, ErrorStatus, RetryAfterSeconds, ProviderTrace, CreatedAtUtc, UpdatedAtUtc, CompletedAtUtc FROM [assistant].AgentTurns WHERE Id=@id;", new { id }, cancellationToken);

    public Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<AgentTurn>(QueryConsistency.Strong, "Assistant.GetTurnByRequestIdAsync", "SELECT Id, ConversationId, RequestId, RequestFingerprint, Status, BusinessAction, UserText, AssistantText, ProcessingToken, ErrorCode, ErrorMessage, ErrorStatus, RetryAfterSeconds, ProviderTrace, CreatedAtUtc, UpdatedAtUtc, CompletedAtUtc FROM [assistant].AgentTurns WHERE ConversationId=@conversationId AND RequestId=@requestId;", new { conversationId, requestId }, cancellationToken);

    public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken) =>
        executor.QueryAsync<AgentTurn>(QueryConsistency.Strong, "Assistant.ListTurnsForConversationAsync", "SELECT Id, ConversationId, RequestId, RequestFingerprint, Status, BusinessAction, UserText, AssistantText, ProcessingToken, ErrorCode, ErrorMessage, ErrorStatus, RetryAfterSeconds, ProviderTrace, CreatedAtUtc, UpdatedAtUtc, CompletedAtUtc FROM [assistant].AgentTurns WHERE ConversationId=@conversationId ORDER BY CreatedAtUtc DESC;", new { conversationId }, cancellationToken);

    public async Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        TurnStatus? status,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        (int safePage, int safeSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        const string sql = """
            SELECT COUNT(*) FROM [assistant].AgentTurns AS c WHERE (@conversationId IS NULL OR c.ConversationId=@conversationId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR (@Parsed IS NOT NULL AND (c.Id=@Parsed OR c.ConversationId=@Parsed)) OR (@Parsed IS NULL AND (CHARINDEX(@Term,c.RequestId)>0 OR CHARINDEX(@Term,c.UserText)>0 OR CHARINDEX(@Term,c.AssistantText)>0 OR CHARINDEX(@Term,c.ErrorCode)>0 OR CHARINDEX(@Term,c.ErrorMessage)>0)));
            SELECT c.Id, c.ConversationId, c.RequestId, c.RequestFingerprint, c.Status, c.BusinessAction, c.UserText, c.AssistantText, c.ProcessingToken, c.ErrorCode, c.ErrorMessage, c.ErrorStatus, c.RetryAfterSeconds, c.ProviderTrace, c.CreatedAtUtc, c.UpdatedAtUtc, c.CompletedAtUtc FROM [assistant].AgentTurns AS c WHERE (@conversationId IS NULL OR c.ConversationId=@conversationId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR (@Parsed IS NOT NULL AND (c.Id=@Parsed OR c.ConversationId=@Parsed)) OR (@Parsed IS NULL AND (CHARINDEX(@Term,c.RequestId)>0 OR CHARINDEX(@Term,c.UserText)>0 OR CHARINDEX(@Term,c.AssistantText)>0 OR CHARINDEX(@Term,c.ErrorCode)>0 OR CHARINDEX(@Term,c.ErrorMessage)>0))) ORDER BY c.CreatedAtUtc DESC,c.Id DESC OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
            """;
        (int total, IReadOnlyList<AgentTurn> items) = await executor.QueryPageAsync<AgentTurn>(QueryConsistency.Eventual, "Assistant.SearchTurnsAsync", sql, new { conversationId, Status=status?.ToString(), Term=(searchTerm ?? string.Empty).Trim(), Parsed=Guid.TryParse((searchTerm ?? string.Empty).Trim(),out Guid parsed)?(Guid?)parsed:null, Offset=(safePage-1)*safeSize, Limit=safeSize }, cancellationToken);
        return (items, total);
    }
}
