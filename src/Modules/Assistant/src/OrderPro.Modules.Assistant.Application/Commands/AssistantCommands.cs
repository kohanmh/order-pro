using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record SendAssistantMessageCommand(Guid UserId, Guid? CustomerId, string Text) : ICommand<Guid>;

internal sealed class SendAssistantMessageCommandHandler(
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<SendAssistantMessageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(SendAssistantMessageCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        Conversation? conversation = await store.GetOpenConversationAsync(request.UserId, cancellationToken);
        if (conversation is null)
        {
            Result<Conversation> opened = Conversation.Open(request.UserId, request.CustomerId, now);
            if (opened.IsFailure)
            {
                return Result.Failure<Guid>(opened.Error);
            }

            conversation = opened.Value;
            store.AddConversation(conversation);
        }

        Result<ConversationMessage> message = ConversationMessage.Write(conversation.Id, MessageRole.User, request.Text, now);
        if (message.IsFailure)
        {
            return Result.Failure<Guid>(message.Error);
        }

        Result<AgentTurn> turn = AgentTurn.Queue(conversation.Id, request.Text, now);
        if (turn.IsFailure)
        {
            return Result.Failure<Guid>(turn.Error);
        }

        conversation.Touch(now);
        store.AddMessage(message.Value);
        store.AddTurn(turn.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return turn.Value.Id;
    }
}

public sealed record GetAgentTurnQuery(Guid Id, Guid UserId) : IQuery<TurnStatus>;

internal sealed class GetAgentTurnQueryHandler(IAssistantRepository store) : IQueryHandler<GetAgentTurnQuery, TurnStatus>
{
    public async Task<Result<TurnStatus>> Handle(GetAgentTurnQuery request, CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnAsync(request.Id, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<TurnStatus>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<TurnStatus>(AssistantErrors.NotFound);
        }

        return turn.Status;
    }
}

public sealed record ResetConversationCommand(Guid UserId) : ICommand;

internal sealed class ResetConversationCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ResetConversationCommand>
{
    public async Task<Result> Handle(ResetConversationCommand request, CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetOpenConversationAsync(request.UserId, cancellationToken);
        if (conversation is null)
        {
            return Result.Success();
        }

        conversation.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record CheckoutProxyCommand(Guid CartId, string Bearer, string BodyJson, bool Confirm) : ICommand<string>;

internal sealed class CheckoutProxyCommandHandler(IOrderCheckout checkout) : ICommandHandler<CheckoutProxyCommand, string>
{
    public Task<Result<string>> Handle(CheckoutProxyCommand request, CancellationToken cancellationToken) =>
        request.Confirm
            ? checkout.ConfirmAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken)
            : checkout.PreviewAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken);
}

public sealed record ProposeMemoryCommand(Guid UserId, string Content) : ICommand<Guid>;

internal sealed class ProposeMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ProposeMemoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeMemoryCommand request, CancellationToken cancellationToken)
    {
        Result<CustomerMemory> created = CustomerMemory.Propose(request.UserId, request.Content, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddMemory(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record ConfirmMemoryCommand(Guid Id, Guid UserId) : ICommand;
public sealed record UpdateMemoryCommand(Guid Id, Guid UserId, string Content) : ICommand;
public sealed record DeleteMemoryCommand(Guid Id, Guid UserId) : ICommand;

internal sealed class MemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ConfirmMemoryCommand>, ICommandHandler<UpdateMemoryCommand>, ICommandHandler<DeleteMemoryCommand>
{
    public Task<Result> Handle(ConfirmMemoryCommand request, CancellationToken cancellationToken) =>
        Change(request.Id, request.UserId, memory => memory.Confirm(clock.UtcNow), cancellationToken);

    public Task<Result> Handle(UpdateMemoryCommand request, CancellationToken cancellationToken) =>
        Change(request.Id, request.UserId, memory => memory.Update(request.Content, clock.UtcNow), cancellationToken);

    public async Task<Result> Handle(DeleteMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null || memory.UserId != request.UserId)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        store.RemoveMemory(memory);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> Change(Guid id, Guid userId, Func<CustomerMemory, Result> change, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(id, cancellationToken);
        if (memory is null || memory.UserId != userId)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result changed = change(memory);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
