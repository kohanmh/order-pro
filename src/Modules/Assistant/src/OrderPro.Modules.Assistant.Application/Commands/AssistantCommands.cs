using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Directory;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record SendAssistantMessageCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Text,
    string Bearer,
    Guid? ConversationId,
    string? IdempotencyKey) : ICommand<AssistantTurnOutcome>;

internal sealed class SendAssistantMessageCommandHandler(IAssistantTurnRunner runner)
    : ICommandHandler<SendAssistantMessageCommand, AssistantTurnOutcome>
{
    public Task<Result<AssistantTurnOutcome>> Handle(
        SendAssistantMessageCommand request,
        CancellationToken cancellationToken) =>
        runner.RunAsync(
            new AssistantTurnRequest(
                request.UserId,
                request.ConversationId ?? Guid.Empty,
                request.CustomerId,
                request.StoreId,
                request.Bearer,
                request.Text,
                request.IdempotencyKey,
                CreateConversationIfMissing: true),
            cancellationToken);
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

public sealed record ResetConversationCommand(Guid UserId, Guid CustomerId, Guid StoreId) : ICommand;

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

public sealed record CheckoutProxyCommand(
    Guid CartId,
    Guid UserId,
    string Bearer,
    string BodyJson,
    bool Confirm) : ICommand<string>;

internal sealed class CheckoutProxyCommandHandler(
    IOrderCheckout checkout,
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CheckoutProxyCommand, string>
{
    public async Task<Result<string>> Handle(CheckoutProxyCommand request, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(request.BodyJson) ? "{}" : request.BodyJson);
        string cartFingerprint = ComputeFingerprint(request.BodyJson);
        DateTime now = clock.UtcNow;

        if (!request.Confirm)
        {
            Result<string> preview = await checkout.PreviewAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken);
            if (preview.IsFailure)
            {
                return preview;
            }

            var issued = CheckoutPreview.Issue(
                request.CartId,
                request.UserId,
                cartFingerprint,
                preview.Value,
                now,
                TimeSpan.FromMinutes(10));
            store.AddCheckoutPreview(issued);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return JsonSerializer.Serialize(new
            {
                previewToken = issued.Token,
                expiresAtUtc = issued.ExpiresAtUtc,
                preview = JsonSerializer.Deserialize<JsonElement>(preview.Value)
            });
        }

        string token = document.RootElement.TryGetProperty("previewToken", out JsonElement tokenNode)
            ? tokenNode.GetString() ?? string.Empty
            : string.Empty;
        CheckoutPreview? stored = await store.GetCheckoutPreviewByTokenAsync(token, cancellationToken);
        if (stored is null || stored.CartId != request.CartId || stored.UserId != request.UserId)
        {
            return Result.Failure<string>(AssistantErrors.PreviewInvalid);
        }

        Result consume = stored.Consume(token, cartFingerprint, now);
        if (consume.IsFailure)
        {
            return Result.Failure<string>(consume.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await checkout.ConfirmAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken);
    }

    private static string ComputeFingerprint(string bodyJson)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(bodyJson ?? "{}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed record ProposeMemoryCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Category,
    string Content) : ICommand<Guid>;

internal sealed class ProposeMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ProposeMemoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeMemoryCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Category.Replace("_", string.Empty), ignoreCase: true, out MemoryCategory category))
        {
            return Result.Failure<Guid>(AssistantErrors.Invalid);
        }

        Result<CustomerMemory> created = CustomerMemory.Propose(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            category,
            request.Content,
            clock.UtcNow);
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
        Change(request.Id, request.UserId, memory => memory.Confirm(request.UserId, clock.UtcNow), cancellationToken);

    public Task<Result> Handle(UpdateMemoryCommand request, CancellationToken cancellationToken) =>
        Change(request.Id, request.UserId, memory => memory.Update(request.Content, clock.UtcNow), cancellationToken);

    public async Task<Result> Handle(DeleteMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null || memory.UserId != request.UserId)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result rejected = memory.Reject(request.UserId, clock.UtcNow);
        if (rejected.IsFailure)
        {
            return rejected;
        }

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

public sealed record AdminConfirmMemoryCommand(Guid Id, Guid ActorUserId) : ICommand;
public sealed record AdminRejectMemoryCommand(Guid Id, Guid ActorUserId) : ICommand;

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

        Result confirmed = memory.Confirm(request.ActorUserId, clock.UtcNow);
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

        Result rejected = memory.Reject(request.ActorUserId, clock.UtcNow);
        if (rejected.IsFailure)
        {
            return rejected;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record AssistantPartyRef(Guid Id, string Name);

public sealed record ListedConversation(
    Guid Id,
    AssistantPartyRef Customer,
    AssistantPartyRef User,
    AssistantPartyRef Store,
    string Status,
    DateTime UpdatedAtUtc);

public sealed record PaginatedAssistantResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record ListConversationsQuery(
    int Page,
    int PageSize,
    string? Status,
    string Bearer) : IQuery<PaginatedAssistantResult<ListedConversation>>;

internal sealed class ListConversationsQueryHandler(
    IAssistantRepository store,
    IAssistantDirectoryClient directory)
    : IQueryHandler<ListConversationsQuery, PaginatedAssistantResult<ListedConversation>>
{
    public async Task<Result<PaginatedAssistantResult<ListedConversation>>> Handle(
        ListConversationsQuery request,
        CancellationToken cancellationToken)
    {
        ConversationStatus? status = Enum.TryParse(request.Status, true, out ConversationStatus parsed) ? parsed : null;
        (IReadOnlyList<Conversation> items, int total) = await store.SearchConversationsAsync(
            request.Page,
            request.PageSize,
            userId: null,
            customerId: null,
            storeId: null,
            status,
            cancellationToken);

        IReadOnlyDictionary<Guid, string> customers = await directory.GetCustomerNamesAsync(
            items.Select(item => item.CustomerId).ToArray(),
            request.Bearer,
            cancellationToken);
        IReadOnlyDictionary<Guid, string> users = await directory.GetUserNamesAsync(
            items.Select(item => item.UserId).ToArray(),
            request.Bearer,
            cancellationToken);
        IReadOnlyDictionary<Guid, string> stores = await directory.GetStoreNamesAsync(
            items.Select(item => item.StoreId).ToArray(),
            request.Bearer,
            cancellationToken);

        return new PaginatedAssistantResult<ListedConversation>(
            items.Select(item => new ListedConversation(
                item.Id,
                new AssistantPartyRef(item.CustomerId, NameOrEmpty(customers, item.CustomerId)),
                new AssistantPartyRef(item.UserId, NameOrEmpty(users, item.UserId)),
                new AssistantPartyRef(item.StoreId, NameOrEmpty(stores, item.StoreId)),
                item.Status.ToString(),
                item.UpdatedAtUtc)).ToArray(),
            total,
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, 100));
    }

    private static string NameOrEmpty(IReadOnlyDictionary<Guid, string> names, Guid id) =>
        id != Guid.Empty && names.TryGetValue(id, out string? name) ? name : string.Empty;
}

public sealed record ListedMemory(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Category,
    string Value,
    string Status);

public sealed record ListMemoriesQuery(
    int Page,
    int PageSize,
    Guid? CustomerId,
    Guid? StoreId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedMemory>>;

internal sealed class ListMemoriesQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListMemoriesQuery, PaginatedAssistantResult<ListedMemory>>
{
    public async Task<Result<PaginatedAssistantResult<ListedMemory>>> Handle(
        ListMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        MemoryStatus? status = Enum.TryParse(request.Status, true, out MemoryStatus parsed) ? parsed : null;
        (IReadOnlyList<CustomerMemory> items, int total) = await store.SearchMemoriesAsync(
            request.Page,
            request.PageSize,
            request.CustomerId,
            request.StoreId,
            status,
            cancellationToken);
        return new PaginatedAssistantResult<ListedMemory>(
            items.Select(item => new ListedMemory(
                item.Id,
                item.UserId,
                item.CustomerId,
                item.StoreId,
                item.Category.ToString(),
                item.Content,
                item.Status.ToString())).ToArray(),
            total,
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, 100));
    }
}

public sealed record ListedTurn(
    Guid Id,
    Guid ConversationId,
    string Status,
    string RequestId,
    DateTime CreatedAtUtc,
    string? ErrorCode);

public sealed record ListTurnsQuery(
    int Page,
    int PageSize,
    Guid? ConversationId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedTurn>>;

internal sealed class ListTurnsQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListTurnsQuery, PaginatedAssistantResult<ListedTurn>>
{
    public async Task<Result<PaginatedAssistantResult<ListedTurn>>> Handle(
        ListTurnsQuery request,
        CancellationToken cancellationToken)
    {
        TurnStatus? status = Enum.TryParse(request.Status, true, out TurnStatus parsed) ? parsed : null;
        (IReadOnlyList<AgentTurn> items, int total) = await store.SearchTurnsAsync(
            request.Page,
            request.PageSize,
            request.ConversationId,
            status,
            cancellationToken);
        return new PaginatedAssistantResult<ListedTurn>(
            items.Select(item => new ListedTurn(
                item.Id,
                item.ConversationId,
                item.Status.ToString(),
                item.RequestId,
                item.CreatedAtUtc,
                item.ErrorCode)).ToArray(),
            total,
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, 100));
    }
}

public sealed record ListedMessage(
    Guid Id,
    Guid ConversationId,
    string Role,
    string Body,
    string? ToolName,
    DateTime CreatedAtUtc);

public sealed record ListMessagesQuery(
    int Page,
    int PageSize,
    Guid? ConversationId,
    string? Role,
    string? ToolName) : IQuery<PaginatedAssistantResult<ListedMessage>>;

internal sealed class ListMessagesQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListMessagesQuery, PaginatedAssistantResult<ListedMessage>>
{
    public async Task<Result<PaginatedAssistantResult<ListedMessage>>> Handle(
        ListMessagesQuery request,
        CancellationToken cancellationToken)
    {
        MessageRole? role = Enum.TryParse(request.Role, true, out MessageRole parsed) ? parsed : null;
        (IReadOnlyList<ConversationMessage> items, int total) = await store.SearchMessagesAsync(
            request.Page,
            request.PageSize,
            request.ConversationId,
            role,
            request.ToolName,
            cancellationToken);
        return new PaginatedAssistantResult<ListedMessage>(
            items.Select(item => new ListedMessage(
                item.Id,
                item.ConversationId,
                item.Role.ToString(),
                item.Body,
                item.ToolName,
                item.CreatedAtUtc)).ToArray(),
            total,
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, 100));
    }
}

public sealed record RunAssistantRetentionCommand : ICommand<int>;

internal sealed class RunAssistantRetentionCommandHandler(
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RunAssistantRetentionCommand, int>
{
    public async Task<Result<int>> Handle(RunAssistantRetentionCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        IReadOnlyList<AgentTurn> orphans = await store.ListOrphanedTurnsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (AgentTurn turn in orphans)
        {
            turn.Fail("orphaned_turn", "نوبت رهاشده بازیابی و بسته شد.", 409, now);
        }

        IReadOnlyList<Conversation> stale = await store.ListStaleLeasedConversationsAsync(now.AddMinutes(-15), 100, cancellationToken);
        foreach (Conversation conversation in stale)
        {
            conversation.ClearStaleLease(now);
        }

        int purgedConversations = await store.PurgeClosedConversationsAsync(now.AddDays(-90), cancellationToken);
        int purgedMemories = await store.PurgeRejectedMemoriesAsync(now.AddDays(-180), cancellationToken);
        int purgedTools = await store.PurgeToolMessagesAsync(now.AddDays(-14), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return orphans.Count + stale.Count + purgedConversations + purgedMemories + purgedTools;
    }
}
