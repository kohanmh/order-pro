using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;

namespace OrderPro.Modules.Assistant.Infrastructure.Memories.Queries;

internal sealed class CustomerMemoryQueryRepository(IDapperQueryExecutor<AssistantQueryModule> executor) : ICustomerMemoryQueryRepository
{
    public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        CancellationToken cancellationToken) =>
        executor.QueryAsync<CustomerMemory>(QueryConsistency.Strong, "Assistant.ListCustomerMemoriesAsync", "SELECT Id, UserId, CustomerId, StoreId, Category, Content, ValueHash, Status, SourceTurnId, ProposedByUserId, ConfirmedByUserId, RejectedByUserId, ConfirmedAtUtc, RejectedAtUtc, ExpiresAtUtc, CreatedAtUtc, UpdatedAtUtc FROM [assistant].CustomerMemories WHERE CustomerId=@customerId AND StoreId=@storeId AND Status<>N'Rejected' AND (ExpiresAtUtc IS NULL OR ExpiresAtUtc>@now) ORDER BY Status,UpdatedAtUtc DESC;", new { customerId, storeId, now }, cancellationToken);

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
        (int safePage, int safeSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        const string sql = """
            SELECT COUNT(*) FROM [assistant].CustomerMemories AS c WHERE (@customerId IS NULL OR c.CustomerId=@customerId) AND (@storeId IS NULL OR c.StoreId=@storeId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR CHARINDEX(@Term,c.Content)>0 OR CHARINDEX(@Term,c.Category)>0 OR CHARINDEX(@Term,c.Status)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.CustomerId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.StoreId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.UserId))>0 OR c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds) WITH ([value] uniqueidentifier '$')) OR c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds) WITH ([value] uniqueidentifier '$')) OR c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds) WITH ([value] uniqueidentifier '$')));
            SELECT c.Id, c.UserId, c.CustomerId, c.StoreId, c.Category, c.Content, c.ValueHash, c.Status, c.SourceTurnId, c.ProposedByUserId, c.ConfirmedByUserId, c.RejectedByUserId, c.ConfirmedAtUtc, c.RejectedAtUtc, c.ExpiresAtUtc, c.CreatedAtUtc, c.UpdatedAtUtc FROM [assistant].CustomerMemories AS c WHERE (@customerId IS NULL OR c.CustomerId=@customerId) AND (@storeId IS NULL OR c.StoreId=@storeId) AND (@Status IS NULL OR c.Status=@Status) AND (@Term=N'' OR CHARINDEX(@Term,c.Content)>0 OR CHARINDEX(@Term,c.Category)>0 OR CHARINDEX(@Term,c.Status)>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.Id))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.CustomerId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.StoreId))>0 OR CHARINDEX(@Term,CONVERT(varchar(36),c.UserId))>0 OR c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds) WITH ([value] uniqueidentifier '$')) OR c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds) WITH ([value] uniqueidentifier '$')) OR c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds) WITH ([value] uniqueidentifier '$'))) ORDER BY c.UpdatedAtUtc DESC,c.Id DESC OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
            """;
        (int total, IReadOnlyList<CustomerMemory> items) = await executor.QueryPageAsync<CustomerMemory>(QueryConsistency.Eventual, "Assistant.SearchMemoriesAsync", sql, new { customerId, storeId, Status=status?.ToString(), Term=(searchTerm ?? string.Empty).Trim(), CustomerIds=JsonSerializer.Serialize(matchedCustomerIds), StoreIds=JsonSerializer.Serialize(matchedStoreIds), UserIds=JsonSerializer.Serialize(matchedUserIds), Offset=(safePage-1)*safeSize, Limit=safeSize }, cancellationToken);
        return (items, total);
    }
}
