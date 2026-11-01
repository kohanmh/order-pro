using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

public sealed record ListCustomerMemoriesQuery(
    Guid CustomerId,
    Guid StoreId,
    string Bearer)
    : IQuery<IReadOnlyList<AssistantChatMemory>>;
