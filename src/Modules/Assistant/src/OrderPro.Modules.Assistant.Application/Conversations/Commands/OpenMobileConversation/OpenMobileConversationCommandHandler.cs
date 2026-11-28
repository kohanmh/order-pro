using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.OpenMobileConversation;

internal sealed class OpenMobileConversationCommandHandler(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IRuntimeSettingsClient runtimeSettings,
    AssistantRuntimeOptions runtimeOptions,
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
        int llmTimeoutSeconds = Math.Clamp(
            await runtimeSettings.GetIntAsync("LLM_TIMEOUT_SECONDS", runtimeOptions.TimeoutSeconds, cancellationToken),
            5,
            180);
        int turnDeadlineSeconds = Math.Clamp(
            await runtimeSettings.GetIntAsync(
                "ASSISTANT_TURN_DEADLINE_SECONDS",
                runtimeOptions.TurnDeadlineSeconds,
                cancellationToken),
            5,
            180);
        return new MobileConversationResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            conversation.Title,
            conversation.Status == ConversationStatus.Open,
            pending?.RequestId,
            Math.Max(llmTimeoutSeconds, turnDeadlineSeconds) + 5);
    }
}
