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

public sealed record CloseConversationCommand(Guid Id) : ICommand;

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

public sealed record AdminConfirmMemoryCommand(Guid Id) : ICommand;
public sealed record AdminRejectMemoryCommand(Guid Id) : ICommand;

internal sealed class AdminMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdminConfirmMemoryCommand>, ICommandHandler<AdminRejectMemoryCommand>
{
    public async Task<Result> Handle(AdminConfirmMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result confirmed = memory.Confirm(clock.UtcNow);
        if (confirmed.IsFailure)
        {
            return confirmed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(AdminRejectMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        store.RemoveMemory(memory);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ListedConversation(Guid Id, Guid UserId, Guid? CustomerId, string Status, DateTime UpdatedAtUtc);
public sealed record ListConversationsQuery : IQuery<IReadOnlyList<ListedConversation>>;

internal sealed class ListConversationsQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListConversationsQuery, IReadOnlyList<ListedConversation>>
{
    public async Task<Result<IReadOnlyList<ListedConversation>>> Handle(ListConversationsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<Conversation> rows = await store.ListConversationsAsync(cancellationToken);
        return rows.Select(item => new ListedConversation(item.Id, item.UserId, item.CustomerId, item.Status.ToString(), item.UpdatedAtUtc)).ToArray();
    }
}

public sealed record ListedMemory(Guid Id, Guid UserId, string Value, string Status);
public sealed record ListMemoriesQuery : IQuery<IReadOnlyList<ListedMemory>>;

internal sealed class ListMemoriesQueryHandler(IAssistantRepository store) : IQueryHandler<ListMemoriesQuery, IReadOnlyList<ListedMemory>>
{
    public async Task<Result<IReadOnlyList<ListedMemory>>> Handle(ListMemoriesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerMemory> rows = await store.ListMemoriesAsync(cancellationToken);
        return rows.Select(item => new ListedMemory(item.Id, item.UserId, item.Content, item.Status.ToString())).ToArray();
    }
}

public sealed record ListedTurn(Guid Id, Guid ConversationId, string Status, DateTime CreatedAtUtc);
public sealed record ListTurnsQuery(Guid? ConversationId) : IQuery<IReadOnlyList<ListedTurn>>;

internal sealed class ListTurnsQueryHandler(IAssistantRepository store) : IQueryHandler<ListTurnsQuery, IReadOnlyList<ListedTurn>>
{
    public async Task<Result<IReadOnlyList<ListedTurn>>> Handle(ListTurnsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<AgentTurn> rows = await store.ListTurnsAsync(request.ConversationId, cancellationToken);
        return rows.Select(item => new ListedTurn(item.Id, item.ConversationId, item.Status.ToString(), item.CreatedAtUtc)).ToArray();
    }
}

public sealed record ListedMessage(Guid Id, Guid ConversationId, string Role, string Body, DateTime CreatedAtUtc);
public sealed record ListMessagesQuery(Guid? ConversationId) : IQuery<IReadOnlyList<ListedMessage>>;

internal sealed class ListMessagesQueryHandler(IAssistantRepository store) : IQueryHandler<ListMessagesQuery, IReadOnlyList<ListedMessage>>
{
    public async Task<Result<IReadOnlyList<ListedMessage>>> Handle(ListMessagesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConversationMessage> rows = await store.ListMessagesAsync(request.ConversationId, cancellationToken);
        return rows.Select(item => new ListedMessage(item.Id, item.ConversationId, item.Role.ToString(), item.Body, item.CreatedAtUtc)).ToArray();
    }
}
