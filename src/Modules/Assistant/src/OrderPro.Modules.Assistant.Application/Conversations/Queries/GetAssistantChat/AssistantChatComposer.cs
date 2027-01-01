using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

internal static class AssistantChatComposer
{
    public static async Task<AssistantChatResponse> ComposeAsync(
        IAgentTurnQueryRepository agentTurnRepository, IConversationMessageQueryRepository conversationMessageRepository, ICustomerMemoryQueryRepository customerMemoryRepository,
        Conversation conversation,
        DateTime now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConversationMessage> messages = await conversationMessageRepository.ListMessagesForConversationAsync(
            conversation.Id,
            200,
            cancellationToken);
        IReadOnlyList<AgentTurn> turns = await agentTurnRepository.ListTurnsForConversationAsync(
            conversation.Id,
            cancellationToken);
        HashSet<Guid> hiddenTurns = [.. turns
            .Where(item => item.Status == TurnStatus.Failed)
            .Select(item => item.Id)];
        AgentTurn? pending = turns.FirstOrDefault(item => item.Status == TurnStatus.Running);

        IReadOnlyList<CustomerMemory> memories = await customerMemoryRepository.ListCustomerMemoriesAsync(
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
