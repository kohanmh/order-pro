using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record MobileConversationResponse(
    Guid Id,
    Guid CustomerId,
    Guid StoreId,
    string Title,
    bool IsActive,
    string? PendingRequestId);

public sealed record OpenMobileConversationCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer) : ICommand<MobileConversationResponse>;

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

public sealed record MobileTurnResponse(
    Guid TurnId,
    Guid ConversationId,
    string Status,
    string Reply,
    bool Replayed,
    string? ErrorCode,
    int? RetryAfterSeconds);

public sealed record SendMobileTurnCommand(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer,
    string Message,
    string? IdempotencyKey) : ICommand<MobileTurnResponse>;

public sealed class AssistantRuntimeOptions
{
    public int LeaseSeconds { get; init; } = 90;
    public int MaxRounds { get; init; } = 6;
    public int MaxToolCalls { get; init; } = 12;
    public int MaxHistoryMessages { get; init; } = 24;
    public int MemoryContextLimit { get; init; } = 12;
    public int TurnDeadlineSeconds { get; init; } = 60;
}

internal sealed class SendMobileTurnCommandHandler(IAssistantTurnRunner runner)
    : ICommandHandler<SendMobileTurnCommand, MobileTurnResponse>
{
    public async Task<Result<MobileTurnResponse>> Handle(
        SendMobileTurnCommand request,
        CancellationToken cancellationToken)
    {
        Result<AssistantTurnOutcome> result = await runner.RunAsync(
            new AssistantTurnRequest(
                request.UserId,
                request.ConversationId,
                request.CustomerId,
                request.StoreId,
                request.Bearer,
                request.Message,
                request.IdempotencyKey,
                CreateConversationIfMissing: false),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(result.Error);
        }

        AssistantTurnOutcome outcome = result.Value;
        return new MobileTurnResponse(
            outcome.TurnId,
            outcome.ConversationId,
            outcome.Status,
            outcome.Reply,
            outcome.Replayed,
            outcome.ErrorCode,
            outcome.RetryAfterSeconds);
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

public sealed record MobileHistoryMessage(Guid Id, string Role, string Body, DateTime CreatedAtUtc, string? ToolName);

public sealed record MobileHistoryResponse(
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<MobileHistoryMessage> Messages);

public sealed record GetMobileHistoryQuery(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId) : IQuery<MobileHistoryResponse>;

internal sealed class GetMobileHistoryQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetMobileHistoryQuery, MobileHistoryResponse>
{
    public async Task<Result<MobileHistoryResponse>> Handle(
        GetMobileHistoryQuery request,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result.Failure<MobileHistoryResponse>(AssistantErrors.NotFound);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<MobileHistoryResponse>(scope.Error);
        }

        IReadOnlyList<ConversationMessage> messages = await store.ListMessagesForConversationAsync(
            conversation.Id,
            200,
            cancellationToken);
        IReadOnlyList<AgentTurn> turns = await store.ListTurnsForConversationAsync(conversation.Id, cancellationToken);
        var hiddenTurns = turns
            .Where(item => item.Status == TurnStatus.Failed)
            .Select(item => item.Id)
            .ToHashSet();
        return new MobileHistoryResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            messages
                .Where(item => item.Role is MessageRole.User or MessageRole.Assistant)
                .Where(item => item.TurnId is null || !hiddenTurns.Contains(item.TurnId.Value))
                .Select(item => new MobileHistoryMessage(
                    item.Id,
                    item.Role.ToString(),
                    item.Body,
                    item.CreatedAtUtc,
                    item.ToolName))
                .ToArray());
    }
}

public sealed record MobileTurnStatusResponse(
    Guid TurnId,
    string Status,
    string? Reply,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds);

public sealed record GetMobileTurnStatusQuery(Guid UserId, Guid TurnId) : IQuery<MobileTurnStatusResponse>;

internal sealed class GetMobileTurnStatusQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetMobileTurnStatusQuery, MobileTurnStatusResponse>
{
    public async Task<Result<MobileTurnStatusResponse>> Handle(
        GetMobileTurnStatusQuery request,
        CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnAsync(request.TurnId, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<MobileTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<MobileTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return new MobileTurnStatusResponse(
            turn.Id,
            turn.Status.ToString(),
            turn.AssistantText,
            turn.ErrorCode,
            turn.ErrorMessage,
            turn.RetryAfterSeconds);
    }
}
