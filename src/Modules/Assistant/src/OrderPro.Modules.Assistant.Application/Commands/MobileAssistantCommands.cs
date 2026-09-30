using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record MobileConversationResponse(Guid Id, Guid CustomerId, Guid StoreId, bool IsActive);

public sealed record OpenMobileConversationCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer) : ICommand<MobileConversationResponse>;

internal sealed class OpenMobileConversationCommandHandler(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<OpenMobileConversationCommand, MobileConversationResponse>
{
    public async Task<Result<MobileConversationResponse>> Handle(
        OpenMobileConversationCommand request,
        CancellationToken cancellationToken)
    {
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
        Conversation? conversation = await store.GetOpenConversationAsync(request.UserId, cancellationToken);
        if (conversation is null)
        {
            Result<Conversation> opened = Conversation.Open(request.UserId, request.CustomerId, now);
            if (opened.IsFailure)
            {
                return Result.Failure<MobileConversationResponse>(opened.Error);
            }

            conversation = opened.Value;
            store.AddConversation(conversation);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new MobileConversationResponse(
            conversation.Id,
            conversation.CustomerId ?? request.CustomerId,
            request.StoreId,
            conversation.Status == ConversationStatus.Open);
    }
}

public sealed record MobileTurnResponse(
    Guid TurnId,
    Guid ConversationId,
    string Status,
    string Reply,
    bool Replayed);

public sealed record SendMobileTurnCommand(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer,
    string Message) : ICommand<MobileTurnResponse>;

internal sealed class SendMobileTurnCommandHandler(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<SendMobileTurnCommand, MobileTurnResponse>
{
    public async Task<Result<MobileTurnResponse>> Handle(
        SendMobileTurnCommand request,
        CancellationToken cancellationToken)
    {
        Result access = await customers.EnsureAccessibleAsync(
            request.CustomerId,
            request.StoreId,
            request.Bearer,
            cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(access.Error);
        }

        Conversation? conversation = await store.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null
            || conversation.UserId != request.UserId
            || conversation.Status != ConversationStatus.Open)
        {
            return Result.Failure<MobileTurnResponse>(AssistantErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        Result<ConversationMessage> userMessage = ConversationMessage.Write(
            conversation.Id,
            MessageRole.User,
            request.Message,
            now);
        if (userMessage.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(userMessage.Error);
        }

        Result<AgentTurn> queued = AgentTurn.Queue(conversation.Id, request.Message, now);
        if (queued.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(queued.Error);
        }

        const string reply = "Your message was received.";
        Result completed = queued.Value.Complete(reply, now);
        if (completed.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(completed.Error);
        }

        Result<ConversationMessage> assistantMessage = ConversationMessage.Write(
            conversation.Id,
            MessageRole.Assistant,
            reply,
            now);
        if (assistantMessage.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(assistantMessage.Error);
        }

        conversation.Touch(now);
        store.AddMessage(userMessage.Value);
        store.AddMessage(assistantMessage.Value);
        store.AddTurn(queued.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new MobileTurnResponse(
            queued.Value.Id,
            conversation.Id,
            queued.Value.Status.ToString(),
            reply,
            false);
    }
}

public sealed record ResetMobileConversationCommand(Guid UserId, Guid ConversationId) : ICommand;

internal sealed class ResetMobileConversationCommandHandler(
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ResetMobileConversationCommand>
{
    public async Task<Result> Handle(ResetMobileConversationCommand request, CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        conversation.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
