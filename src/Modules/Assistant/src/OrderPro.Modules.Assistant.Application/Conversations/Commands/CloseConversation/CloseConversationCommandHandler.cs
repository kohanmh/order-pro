using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.CloseConversation;

internal sealed class CloseConversationCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CloseConversationCommand>
{
    public async Task<Result> Handle(CloseConversationCommand request, CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetConversationAsync(request.Id, cancellationToken);
        if (conversation is null)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        conversation.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
