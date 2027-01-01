using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.ResetMobileConversation;

internal sealed class ResetMobileConversationCommandHandler(
    IConversationCommandRepository conversationRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ResetMobileConversationCommand>
{
    public async Task<Result> Handle(ResetMobileConversationCommand request, CancellationToken cancellationToken)
    {
        Conversation? conversation = await conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        conversation.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
