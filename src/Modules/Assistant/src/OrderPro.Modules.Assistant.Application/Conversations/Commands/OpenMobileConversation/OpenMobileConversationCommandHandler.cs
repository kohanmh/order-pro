using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.OpenMobileConversation;

internal sealed class OpenMobileConversationCommandHandler(
    IAgentTurnCommandRepository agentTurnRepository, IConversationCommandRepository conversationRepository,
    ICustomerStoreAccessApi customers,
    IIdentityRuntimeSettingsApi identity,
    AssistantRuntimeOptions runtimeOptions,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<OpenMobileConversationCommand, MobileConversationResponse>
{
    public async Task<Result<MobileConversationResponse>> Handle(
        OpenMobileConversationCommand request,
        CancellationToken cancellationToken)
    {
        if (!await identity.GetBoolRuntimeSettingAsync("ASSISTANT_ENABLED", true, cancellationToken))
        {
            return Result.Failure<MobileConversationResponse>(AssistantErrors.Disabled);
        }

        if (!await customers.IsStoreAccessibleAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cancellationToken))
        {
            return Result.Failure<MobileConversationResponse>(AssistantErrors.Invalid);
        }

        DateTime now = clock.UtcNow;
        Conversation? conversation = await conversationRepository.GetOpenConversationAsync(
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
            conversationRepository.Add(conversation);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<MobileConversationResponse>(scope.Error);
        }

        conversation.AssignStoreIfMissing(request.StoreId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        AgentTurn? pending = await agentTurnRepository.GetProcessingTurnAsync(conversation.Id, cancellationToken);
        int llmTimeoutSeconds = Math.Clamp(
            await identity.GetIntRuntimeSettingAsync(
                "LLM_TIMEOUT_SECONDS",
                runtimeOptions.TimeoutSeconds,
                cancellationToken),
            5,
            180);
        int turnDeadlineSeconds = Math.Clamp(
            await identity.GetIntRuntimeSettingAsync(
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
