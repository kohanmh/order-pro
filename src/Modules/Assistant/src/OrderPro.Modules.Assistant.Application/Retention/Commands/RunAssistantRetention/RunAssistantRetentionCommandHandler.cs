using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Retention.Commands.RunAssistantRetention;

internal sealed class RunAssistantRetentionCommandHandler(
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RunAssistantRetentionCommand, int>
{
    public async Task<Result<int>> Handle(RunAssistantRetentionCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        IReadOnlyList<AgentTurn> orphans = await store.ListOrphanedTurnsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (AgentTurn turn in orphans)
        {
            turn.Fail("orphaned_turn", "نوبت رهاشده بازیابی و بسته شد.", 409, now);
        }

        IReadOnlyList<Conversation> stale = await store.ListStaleLeasedConversationsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (Conversation conversation in stale)
        {
            conversation.ClearStaleLease(now);
        }

        int purgedConversations = await store.PurgeClosedConversationsAsync(now.AddDays(-90), cancellationToken);
        int purgedMemories = await store.PurgeRejectedMemoriesAsync(now.AddDays(-180), cancellationToken);
        int purgedTools = await store.PurgeToolMessagesAsync(now.AddDays(-14), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return orphans.Count + stale.Count + purgedConversations + purgedMemories + purgedTools;
    }
}
