using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.OpenMobileConversation;

internal sealed class OpenMobileConversationCommandHandler(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IRuntimeSettingsClient runtimeSettings,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<OpenMobileConversationCommand, MobileConversationResponse>
{
    public async Task<Result<MobileConversationResponse>> Handle(
        OpenMobileConversationCommand request,
        CancellationToken cancellationToken)
    {
        if (!await runtimeSettings.GetBoolAsync("ASSISTANT_ENABLED", true, cancellationToken))
        {
            return Result.Failure<MobileConversationResponse>(AssistantErrors.Disabled);
        }

        Result access = await customers.EnsureAccessibleAsync(
            request.CustomerId,
            request.StoreId,
            request.Bearer,
            cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<MobileConversationResponse>(access.Error);
        }

        DateTime now = clock.UtcNow;
        Conversation? conversation = await store.GetOpenConversationAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (conversation is null)
        {
            Result<Conversation> opened = Conversation.Open(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                now);
            if (opened.IsFailure)
            {
                return Result.Failure<MobileConversationResponse>(opened.Error);
            }

            conversation = opened.Value;
            store.AddConversation(conversation);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<MobileConversationResponse>(scope.Error);
        }

        conversation.AssignStoreIfMissing(request.StoreId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        AgentTurn? pending = await store.GetProcessingTurnAsync(conversation.Id, cancellationToken);
        return new MobileConversationResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            conversation.Title,
            conversation.Status == ConversationStatus.Open,
            pending?.RequestId);
    }
}
