using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Retention.Commands.RunAssistantRetention;

internal sealed class RunAssistantRetentionCommandHandler(
    IAgentTurnCommandRepository agentTurnRepository, IConversationCommandRepository conversationRepository, IConversationMessageCommandRepository conversationMessageRepository, ICustomerMemoryCommandRepository customerMemoryRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RunAssistantRetentionCommand, int>
{
    public async Task<Result<int>> Handle(RunAssistantRetentionCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        IReadOnlyList<AgentTurn> orphans = await agentTurnRepository.ListOrphanedTurnsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (AgentTurn turn in orphans)
        {
            turn.Fail("orphaned_turn", "نوبت رهاشده بازیابی و بسته شد.", 409, now);
        }

        IReadOnlyList<Conversation> stale = await conversationRepository.ListStaleLeasedConversationsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (Conversation conversation in stale)
        {
            conversation.ClearStaleLease(now);
        }

        int purgedConversations = await conversationRepository.PurgeClosedConversationsAsync(now.AddDays(-90), cancellationToken);
        int purgedMemories = await customerMemoryRepository.PurgeRejectedMemoriesAsync(now.AddDays(-180), cancellationToken);
        int purgedTools = await conversationMessageRepository.PurgeToolMessagesAsync(now.AddDays(-14), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return orphans.Count + stale.Count + purgedConversations + purgedMemories + purgedTools;
    }
}
