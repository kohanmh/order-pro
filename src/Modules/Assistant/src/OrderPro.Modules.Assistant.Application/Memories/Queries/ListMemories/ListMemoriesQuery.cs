using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;

public sealed record ListMemoriesQuery(
    int Page,
    int PageSize,
    Guid? CustomerId,
    Guid? StoreId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedMemory>>;
