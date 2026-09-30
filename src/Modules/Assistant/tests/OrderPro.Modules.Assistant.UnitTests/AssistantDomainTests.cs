using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests;

public sealed class AssistantDomainTests
{
    [Fact]
    public void Conversation_requires_user_and_can_close()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(Conversation.Open(Guid.Empty, null, now).IsFailure);

        Conversation conversation = Conversation.Open(Guid.NewGuid(), Guid.Empty, now).Value;
        Assert.Equal(ConversationStatus.Open, conversation.Status);
        Assert.Null(conversation.CustomerId);

        conversation.Close(now.AddMinutes(1));
        Assert.Equal(ConversationStatus.Closed, conversation.Status);
    }

    [Fact]
    public void Message_and_turn_reject_empty_body()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var conversationId = Guid.NewGuid();

        Assert.True(ConversationMessage.Write(Guid.Empty, MessageRole.User, "hello", now).IsFailure);
        Assert.True(ConversationMessage.Write(conversationId, MessageRole.User, "  ", now).IsFailure);
        Assert.True(AgentTurn.Queue(conversationId, "  ", now).IsFailure);
        Assert.Equal(TurnStatus.Queued, AgentTurn.Queue(conversationId, "hello", now).Value.Status);
    }

    [Fact]
    public void Memory_propose_confirm_and_update()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(CustomerMemory.Propose(Guid.Empty, "prefers tea", now).IsFailure);

        CustomerMemory memory = CustomerMemory.Propose(Guid.NewGuid(), " prefers tea ", now).Value;
        Assert.Equal(MemoryStatus.Proposed, memory.Status);
        Assert.True(memory.Confirm(now.AddMinutes(1)).IsSuccess);
        Assert.Equal(MemoryStatus.Confirmed, memory.Status);
        Assert.True(memory.Update("  ", now).IsFailure);
        Assert.True(memory.Update("prefers coffee", now.AddMinutes(2)).IsSuccess);
        Assert.Equal("prefers coffee", memory.Content);
    }

    [Fact]
    public void AgentTurn_complete_requires_open_queue()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        AgentTurn turn = AgentTurn.Queue(Guid.NewGuid(), "hello", now).Value;
        Assert.True(turn.Complete("Your message was received.", now).IsSuccess);
        Assert.Equal(TurnStatus.Completed, turn.Status);
        Assert.True(turn.Complete("again", now).IsFailure);
    }
}
