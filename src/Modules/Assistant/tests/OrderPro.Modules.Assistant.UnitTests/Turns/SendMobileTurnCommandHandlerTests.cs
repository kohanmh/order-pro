using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Turns.Commands.SendMobileTurn;

namespace OrderPro.Modules.Assistant.UnitTests.Turns;

public sealed class SendMobileTurnCommandHandlerTests
{
    [Fact]
    public async Task Handler_forwards_mobile_scope_and_maps_completed_result()
    {
        var runner = new RecordingRunner();
        var handler = new SendMobileTurnCommandHandler(runner);
        var userId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();

        Result<MobileTurnResponse> result = await handler.Handle(
            new SendMobileTurnCommand(
                userId,
                conversationId,
                customerId,
                storeId,
                "Bearer mobile",
                "سبد من را نشان بده",
                "mobile-idempotency-2026"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(conversationId, runner.Request.ConversationId);
        Assert.Equal(customerId, runner.Request.CustomerId);
        Assert.Equal(storeId, runner.Request.StoreId);
        Assert.Equal("Bearer mobile", runner.Request.Bearer);
        Assert.Equal("سبد من را نشان بده", runner.Request.Message);
        Assert.False(runner.Request.CreateConversationIfMissing);
        Assert.Equal("Completed", result.Value.Status);
        Assert.Equal("پاسخ تست", result.Value.Reply);
    }

    private sealed class RecordingRunner : IAssistantTurnRunner
    {
        public AssistantTurnRequest Request { get; private set; } = null!;

        public Task<Result<AssistantTurnOutcome>> RunAsync(
            AssistantTurnRequest request,
            CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult<Result<AssistantTurnOutcome>>(
                new AssistantTurnOutcome(
                    Guid.NewGuid(),
                    request.ConversationId,
                    "Completed",
                    "پاسخ تست",
                    false,
                    null,
                    null,
                    null));
        }
    }
}
