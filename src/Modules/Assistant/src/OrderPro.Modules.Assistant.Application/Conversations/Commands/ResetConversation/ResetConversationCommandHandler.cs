using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.ResetConversation;

internal sealed class ResetConversationCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ResetConversationCommand>
{
    public async Task<Result> Handle(ResetConversationCommand request, CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetOpenConversationAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (conversation is null)
        {
            return Result.Success();
        }

        conversation.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
