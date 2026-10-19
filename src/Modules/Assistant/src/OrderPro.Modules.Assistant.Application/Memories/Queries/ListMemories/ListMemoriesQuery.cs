using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;

public sealed record ListedMemory(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Category,
    string Value,
    string Status);

public sealed record ListMemoriesQuery(
    int Page,
    int PageSize,
    Guid? CustomerId,
    Guid? StoreId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedMemory>>;
