using OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

public sealed record ListCustomerMemoriesQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId) : IQuery<IReadOnlyList<AssistantChatMemory>>;
