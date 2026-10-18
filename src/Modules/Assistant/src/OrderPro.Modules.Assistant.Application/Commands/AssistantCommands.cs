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

public sealed record AgentTurnStatusResponse(
    Guid Id,
    Guid ConversationId,
    string Status,
    string RequestId,
    string? Reply,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record GetAgentTurnQuery(Guid Id, Guid UserId) : IQuery<AgentTurnStatusResponse>;

internal sealed class GetAgentTurnQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetAgentTurnQuery, AgentTurnStatusResponse>
{
    public async Task<Result<AgentTurnStatusResponse>> Handle(GetAgentTurnQuery request, CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnAsync(request.Id, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return AgentTurnMapping.Map(turn);
    }
}

public sealed record GetAgentTurnByRequestIdQuery(Guid UserId, Guid ConversationId, string RequestId)
    : IQuery<AgentTurnStatusResponse>;

internal sealed class GetAgentTurnByRequestIdQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetAgentTurnByRequestIdQuery, AgentTurnStatusResponse>
{
    public async Task<Result<AgentTurnStatusResponse>> Handle(
        GetAgentTurnByRequestIdQuery request,
        CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnByRequestIdAsync(
            request.ConversationId,
            request.RequestId,
            cancellationToken);
        if (turn is null)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return AgentTurnMapping.Map(turn);
    }
}

file static class AgentTurnMapping
{
    public static AgentTurnStatusResponse Map(AgentTurn turn) =>
        new(
            turn.Id,
            turn.ConversationId,
            turn.Status.ToString(),
            turn.RequestId,
            turn.AssistantText,
            turn.ErrorCode,
            turn.ErrorMessage,
            turn.RetryAfterSeconds,
            turn.CreatedAtUtc,
            turn.UpdatedAtUtc);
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

public sealed record ConfirmMemoryCommand(
    Guid Id,
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    string? ValueHash) : ICommand;

public sealed record UpdateMemoryCommand(
    Guid Id,
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    string Content) : ICommand;

public sealed record DeleteMemoryCommand(Guid Id, Guid ActorUserId, Guid CustomerId, Guid StoreId) : ICommand;

internal sealed class MemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ConfirmMemoryCommand>, ICommandHandler<UpdateMemoryCommand>, ICommandHandler<DeleteMemoryCommand>
{
    public Task<Result> Handle(ConfirmMemoryCommand request, CancellationToken cancellationToken) =>
        Change(
            request.Id,
            request.CustomerId,
            request.StoreId,
            memory => memory.Confirm(request.ActorUserId, clock.UtcNow, request.ValueHash),
            cancellationToken);

    public Task<Result> Handle(UpdateMemoryCommand request, CancellationToken cancellationToken) =>
        Change(
            request.Id,
            request.CustomerId,
            request.StoreId,
            memory => memory.Update(request.Content, clock.UtcNow),
            cancellationToken);

    public async Task<Result> Handle(DeleteMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null || !memory.MatchesScope(request.CustomerId, request.StoreId))
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        store.RemoveMemory(memory);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> Change(
        Guid id,
        Guid customerId,
        Guid storeId,
        Func<CustomerMemory, Result> change,
        CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(id, cancellationToken);
        if (memory is null || !memory.MatchesScope(customerId, storeId))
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
    string Title,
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
                item.Title,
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

public sealed record AssistantChatMessage(Guid Id, string Role, string Body, DateTime CreatedAtUtc);

public sealed record AssistantChatMemory(
    Guid Id,
    string Category,
    string Value,
    string ValueHash,
    string Status,
    DateTime UpdatedAtUtc);

public sealed record AssistantChatResponse(
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Title,
    bool IsActive,
    string? PendingRequestId,
    IReadOnlyList<AssistantChatMessage> Messages,
    IReadOnlyList<AssistantChatMemory> Memories);

public sealed record GetAssistantChatQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId) : IQuery<AssistantChatResponse>;

internal sealed class GetAssistantChatQueryHandler(IAssistantRepository store, IDateTimeProvider clock)
    : IQueryHandler<GetAssistantChatQuery, AssistantChatResponse>
{
    public async Task<Result<AssistantChatResponse>> Handle(
        GetAssistantChatQuery request,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetOpenConversationAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (conversation is null)
        {
            return Result.Failure<AssistantChatResponse>(AssistantErrors.NotFound);
        }

        return await AssistantChatComposer.ComposeAsync(store, conversation, clock.UtcNow, cancellationToken);
    }
}

public sealed record ListCustomerMemoriesQuery(Guid CustomerId, Guid StoreId)
    : IQuery<IReadOnlyList<AssistantChatMemory>>;

internal sealed class ListCustomerMemoriesQueryHandler(IAssistantRepository store, IDateTimeProvider clock)
    : IQueryHandler<ListCustomerMemoriesQuery, IReadOnlyList<AssistantChatMemory>>
{
    public async Task<Result<IReadOnlyList<AssistantChatMemory>>> Handle(
        ListCustomerMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerMemory> items = await store.ListCustomerMemoriesAsync(
            request.CustomerId,
            request.StoreId,
            clock.UtcNow,
            cancellationToken);
        return items.Select(AssistantChatComposer.MapMemory).ToArray();
    }
}

file static class AssistantChatComposer
{
    public static async Task<AssistantChatResponse> ComposeAsync(
        IAssistantRepository store,
        Conversation conversation,
        DateTime now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConversationMessage> messages = await store.ListMessagesForConversationAsync(
            conversation.Id,
            200,
            cancellationToken);
        IReadOnlyList<AgentTurn> turns = await store.ListTurnsForConversationAsync(
            conversation.Id,
            cancellationToken);
        var hiddenTurns = turns
            .Where(item => item.Status == TurnStatus.Failed)
            .Select(item => item.Id)
            .ToHashSet();
        AgentTurn? pending = turns.FirstOrDefault(item => item.Status == TurnStatus.Running);

        IReadOnlyList<CustomerMemory> memories = await store.ListCustomerMemoriesAsync(
            conversation.CustomerId,
            conversation.StoreId,
            now,
            cancellationToken);

        return new AssistantChatResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            conversation.Title,
            conversation.Status == ConversationStatus.Open,
            pending?.RequestId,
            messages
                .Where(item => item.Role is MessageRole.User or MessageRole.Assistant)
                .Where(item => item.TurnId is null || !hiddenTurns.Contains(item.TurnId.Value))
                .Select(item => new AssistantChatMessage(item.Id, item.Role.ToString(), item.Body, item.CreatedAtUtc))
                .ToArray(),
            memories.Select(MapMemory).ToArray());
    }

    public static AssistantChatMemory MapMemory(CustomerMemory item) =>
        new(item.Id, item.Category.ToString(), item.Content, item.ValueHash, item.Status.ToString(), item.UpdatedAtUtc);
}
