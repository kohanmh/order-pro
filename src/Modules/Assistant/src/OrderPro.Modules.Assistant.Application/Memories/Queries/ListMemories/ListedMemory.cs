namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;

public sealed record ListedMemory(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Category,
    string Value,
    string Status);
