using System.Reflection;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.UnitTests;

public sealed class AssistantDomainTests
{
    [Fact]
    public void Conversation_requires_full_scope_and_isolates_store()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(Conversation.Open(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), now).IsFailure);

        var userId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Conversation conversation = Conversation.Open(userId, customerId, storeId, now).Value;
        Assert.Equal(ConversationStatus.Open, conversation.Status);
        Assert.True(conversation.EnsureScope(userId, customerId, Guid.NewGuid()).IsFailure);
        Assert.True(conversation.EnsureScope(userId, customerId, storeId).IsSuccess);
        Assert.True(conversation.EnsureScope(Guid.NewGuid(), customerId, storeId).IsFailure);
        Assert.True(conversation.EnsureScope(userId, Guid.NewGuid(), storeId).IsFailure);

        conversation.SetTitle("  گفتگوی فروش  ", now);
        Assert.Equal("گفتگوی فروش", conversation.Title);
        conversation.Close(now.AddMinutes(1));
        Assert.Equal(ConversationStatus.Closed, conversation.Status);
    }

    [Fact]
    public void EnsureScope_allows_legacy_unassigned_store()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Conversation conversation = Conversation.Open(userId, customerId, storeId, now).Value;
        PropertyInfo property = typeof(Conversation).GetProperty(nameof(Conversation.StoreId))
            ?? throw new InvalidOperationException("Conversation.StoreId property was not found.");
        MethodInfo setter = property.GetSetMethod(nonPublic: true)
            ?? throw new InvalidOperationException("Conversation.StoreId setter was not found.");
        setter.Invoke(conversation, [Conversation.UnassignedStoreId]);

        Assert.True(conversation.EnsureScope(userId, customerId, storeId).IsSuccess);
        conversation.AssignStoreIfMissing(storeId);
        Assert.Equal(storeId, conversation.StoreId);
        Assert.True(conversation.EnsureScope(userId, customerId, Guid.NewGuid()).IsFailure);
    }

    [Fact]
    public void Lease_serializes_and_rejects_stale_token()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Conversation conversation = Conversation.Open(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now).Value;
        Guid token = conversation.TryAcquireLease(now, TimeSpan.FromSeconds(30)).Value;
        Assert.True(conversation.TryAcquireLease(now.AddSeconds(1), TimeSpan.FromSeconds(30)).IsFailure);
        Assert.True(conversation.RenewLease(token, now.AddSeconds(2)).IsSuccess);
        Assert.True(conversation.ReleaseLease(Guid.NewGuid()).IsFailure);
        Assert.True(conversation.ReleaseLease(token).IsSuccess);
    }

    [Fact]
    public void Turn_idempotency_fingerprint_and_fail()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var conversationId = Guid.NewGuid();
        Assert.True(AgentTurn.NormalizeRequestId("short").IsFailure);

        AgentTurn turn = AgentTurn.Start(conversationId, "idempotency-key-1234", "hello", Guid.NewGuid(), now).Value;
        Assert.Equal(TurnStatus.Running, turn.Status);
        Assert.True(turn.EnsureFingerprint("other").IsFailure);
        Assert.True(turn.Complete("پاسخ", now).IsSuccess);
        Assert.Equal(TurnStatus.Completed, turn.Status);
        Assert.Equal(now, turn.UpdatedAtUtc);
        Assert.True(turn.Complete("again", now).IsFailure);
    }

    [Fact]
    public void Tool_message_and_memory_reject_keep_audit()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(ConversationMessage.Write(Guid.NewGuid(), MessageRole.Tool, "x", now).IsFailure);
        Assert.True(ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "call-1",
            "search_products",
            """{"query":"شیر"}""",
            """{"success":true}""",
            now).IsSuccess);

        CustomerMemory memory = CustomerMemory.Propose(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            MemoryCategory.PreferredBrand,
            "برند الف",
            now).Value;
        Assert.Equal(MemoryStatus.Proposed, memory.Status);
        Assert.False(memory.IsActiveForContext(now));
        Assert.True(memory.Confirm(Guid.NewGuid(), now.AddMinutes(1)).IsSuccess);
        Assert.True(memory.IsActiveForContext(now.AddMinutes(2)));
        Assert.True(memory.Reject(Guid.NewGuid(), now.AddMinutes(3)).IsSuccess);
        Assert.Equal(MemoryStatus.Rejected, memory.Status);
    }

    [Fact]
    public void Checkout_preview_invalidates_on_fingerprint_change()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var preview = CheckoutPreview.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "fp-1",
            "{}",
            now,
            TimeSpan.FromMinutes(5));
        Assert.True(preview.Consume(preview.Token, "fp-2", now).IsFailure);
        Assert.True(preview.Consume(preview.Token, "fp-1", now).IsSuccess);
        Assert.True(preview.Consume(preview.Token, "fp-1", now).IsFailure);
    }

    [Fact]
    public void Checkout_preview_validate_does_not_consume()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var preview = CheckoutPreview.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "fp-1",
            "{}",
            now,
            TimeSpan.FromMinutes(5));
        Assert.True(preview.ValidateForConfirm(preview.Token, "fp-1", now).IsSuccess);
        Assert.Null(preview.ConsumedAtUtc);
        Assert.True(preview.ValidateForConfirm(preview.Token, "fp-2", now).IsFailure);
        Assert.True(preview.ValidateForConfirm("other-token", "fp-1", now).IsFailure);
        Assert.True(preview.ValidateForConfirm(preview.Token, "fp-1", now.AddMinutes(6)).IsFailure);
        Assert.Null(preview.ConsumedAtUtc);
        Assert.True(preview.Consume(preview.Token, "fp-1", now).IsSuccess);
        Assert.Equal(now, preview.ConsumedAtUtc);
        Assert.True(preview.ValidateForConfirm(preview.Token, "fp-1", now).IsFailure);
        Assert.True(preview.Consume(preview.Token, "fp-1", now).IsFailure);
        Assert.Equal(now, preview.ConsumedAtUtc);
        Assert.True(preview.AllowsOrderingReplay(preview.Token, "fp-1"));
        Assert.False(preview.AllowsOrderingReplay(preview.Token, "fp-2"));
        Assert.False(preview.AllowsOrderingReplay("other-token", "fp-1"));
    }

    [Fact]
    public void Checkout_preview_allows_ordering_replay_only_when_consumed_and_fingerprint_matches()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var preview = CheckoutPreview.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "fp-1",
            "{}",
            now,
            TimeSpan.FromMinutes(5));
        Assert.False(preview.IsConsumed);
        Assert.False(preview.AllowsOrderingReplay(preview.Token, "fp-1"));
        Assert.True(preview.Consume(preview.Token, "fp-1", now).IsSuccess);
        Assert.True(preview.IsConsumed);
        Assert.True(preview.AllowsOrderingReplay(preview.Token, "fp-1"));
        Assert.True(preview.AllowsOrderingReplay(preview.Token, "fp-1"));
        Assert.False(preview.AllowsOrderingReplay(preview.Token, "fp-other"));
    }
}
