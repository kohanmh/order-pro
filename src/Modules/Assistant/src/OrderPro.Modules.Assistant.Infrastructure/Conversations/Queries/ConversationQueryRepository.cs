using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;
using OrderPro.Modules.Assistant.Application.Conversations.Queries;

namespace OrderPro.Modules.Assistant.Infrastructure.Conversations.Queries;

internal sealed class ConversationQueryRepository(IDapperQueryExecutor<AssistantQueryModule> executor) : IConversationQueryRepository
{
    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<Conversation>(QueryConsistency.Strong, "Assistant.GetConversationAsync", "SELECT Id, UserId, CustomerId, StoreId, Title, Status, Summary, SummaryThroughMessageId, ProcessingToken, ProcessingStartedAtUtc, CreatedAtUtc, UpdatedAtUtc FROM [assistant].Conversations WHERE Id=@id;", new { id }, cancellationToken);

    public Task<Conversation?> GetOpenConversationAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<Conversation>(QueryConsistency.Strong, "Assistant.GetOpenConversationAsync", "SELECT Id, UserId, CustomerId, StoreId, Title, Status, Summary, SummaryThroughMessageId, ProcessingToken, ProcessingStartedAtUtc, CreatedAtUtc, UpdatedAtUtc FROM [assistant].Conversations WHERE UserId=@userId AND CustomerId=@customerId AND StoreId=@storeId AND Status=N'Open';", new { userId, customerId, storeId }, cancellationToken);

    public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken) =>
        ids.Count == 0 ? Task.FromResult<IReadOnlyList<Conversation>>([]) : executor.QueryAsync<Conversation>(QueryConsistency.Strong, "Assistant.ListConversationsByIdsAsync", "SELECT Id, UserId, CustomerId, StoreId, Title, Status, Summary, SummaryThroughMessageId, ProcessingToken, ProcessingStartedAtUtc, CreatedAtUtc, UpdatedAtUtc FROM [assistant].Conversations WHERE Id IN (SELECT [value] FROM OPENJSON(@Ids) WITH ([value] uniqueidentifier '$'));", new { Ids=JsonSerializer.Serialize(ids) }, cancellationToken);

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
        (int safePage, int safeSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        const string sql = """
            SELECT COUNT(*) FROM [assistant].Conversations AS c WHERE (@userId IS NULL OR c.UserId=@userId) AND (@customerId IS NULL OR c.CustomerId=@customerId) AND (@storeId IS NULL OR c.StoreId=@storeId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR CHARINDEX(@Term,c.Title)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.CustomerId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.UserId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.StoreId))>0 OR c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds) WITH ([value] uniqueidentifier '$')) OR c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds) WITH ([value] uniqueidentifier '$')) OR c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds) WITH ([value] uniqueidentifier '$')));
            SELECT c.Id, c.UserId, c.CustomerId, c.StoreId, c.Title, c.Status, c.Summary, c.SummaryThroughMessageId, c.ProcessingToken, c.ProcessingStartedAtUtc, c.CreatedAtUtc, c.UpdatedAtUtc FROM [assistant].Conversations AS c WHERE (@userId IS NULL OR c.UserId=@userId) AND (@customerId IS NULL OR c.CustomerId=@customerId) AND (@storeId IS NULL OR c.StoreId=@storeId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR CHARINDEX(@Term,c.Title)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.CustomerId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.UserId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.StoreId))>0 OR c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds) WITH ([value] uniqueidentifier '$')) OR c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds) WITH ([value] uniqueidentifier '$')) OR c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds) WITH ([value] uniqueidentifier '$'))) ORDER BY c.UpdatedAtUtc DESC,c.Id DESC OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
            """;
        (int total, IReadOnlyList<Conversation> items) = await executor.QueryPageAsync<Conversation>(QueryConsistency.Eventual, "Assistant.SearchConversationsAsync", sql, new { userId, customerId, storeId, Status=status?.ToString(), Term=(searchTerm ?? string.Empty).Trim(), CustomerIds=JsonSerializer.Serialize(matchedCustomerIds), UserIds=JsonSerializer.Serialize(matchedUserIds), StoreIds=JsonSerializer.Serialize(matchedStoreIds), Offset=(safePage-1)*safeSize, Limit=safeSize }, cancellationToken);
        return (items, total);
    }
}
