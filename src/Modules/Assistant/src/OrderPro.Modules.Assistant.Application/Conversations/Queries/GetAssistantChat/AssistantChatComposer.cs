using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

internal static class AssistantChatComposer
{
    public static async Task<AssistantChatResponse> ComposeAsync(
        IAssistantRepository store,
        Conversation conversation,
        DateTime now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConversationMessage> messages = await store.ListMessagesForConversationAsync(
            conversation.Id,
            200,
            cancellationToken);
        IReadOnlyList<AgentTurn> turns = await store.ListTurnsForConversationAsync(
            conversation.Id,
            cancellationToken);
        HashSet<Guid> hiddenTurns = [.. turns
            .Where(item => item.Status == TurnStatus.Failed)
            .Select(item => item.Id)];
        AgentTurn? pending = turns.FirstOrDefault(item => item.Status == TurnStatus.Running);

        IReadOnlyList<CustomerMemory> memories = await store.ListCustomerMemoriesAsync(
            conversation.CustomerId,
            conversation.StoreId,
            now,
            cancellationToken);

        return new AssistantChatResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            conversation.Title,
            conversation.Status == ConversationStatus.Open,
            pending?.RequestId,
            messages
                .Where(item => item.Role is MessageRole.User or MessageRole.Assistant)
                .Where(item => item.TurnId is null || !hiddenTurns.Contains(item.TurnId.Value))
                .Select(item => new AssistantChatMessage(item.Id, item.Role.ToString(), item.Body, item.CreatedAtUtc))
                .ToArray(),
            memories.Select(MapMemory).ToArray());
    }

    public static AssistantChatMemory MapMemory(CustomerMemory item) =>
        new(item.Id, item.Category.ToString(), item.Content, item.ValueHash, item.Status.ToString(), item.UpdatedAtUtc);
}
