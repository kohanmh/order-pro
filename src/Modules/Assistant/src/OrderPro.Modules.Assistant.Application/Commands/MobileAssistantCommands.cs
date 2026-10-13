using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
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

        return new MobileConversationResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            conversation.Status == ConversationStatus.Open);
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

internal sealed class SendMobileTurnCommandHandler(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IRuntimeSettingsClient runtimeSettings,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IAssistantLlmClient llm,
    IAssistantToolRegistry tools,
    IAssistantRateLimiter rateLimiter,
    IClaimGuard claimGuard,
    AssistantRuntimeOptions runtimeOptions)
    : ICommandHandler<SendMobileTurnCommand, MobileTurnResponse>
{
    public async Task<Result<MobileTurnResponse>> Handle(
        SendMobileTurnCommand request,
        CancellationToken cancellationToken)
    {
        if (!await runtimeSettings.GetBoolAsync("ASSISTANT_ENABLED", true, cancellationToken))
        {
            return Result.Failure<MobileTurnResponse>(AssistantErrors.Disabled);
        }

        Result access = await customers.EnsureAccessibleAsync(
            request.CustomerId,
            request.StoreId,
            request.Bearer,
            cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(access.Error);
        }

        if (!llm.IsConfigured)
        {
            return Result.Failure<MobileTurnResponse>(AssistantErrors.ProviderUnavailable);
        }

        Result budget = await rateLimiter.ReserveTurnAsync(request.UserId, request.CustomerId, cancellationToken);
        if (budget.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(budget.Error);
        }

        Conversation? conversation = await store.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null || conversation.Status != ConversationStatus.Open)
        {
            return Result.Failure<MobileTurnResponse>(AssistantErrors.NotFound);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(scope.Error);
        }

        DateTime now = clock.UtcNow;
        AssistantRuntimeOptions runtime = runtimeOptions;
        Result<Guid> lease = conversation.TryAcquireLease(now, TimeSpan.FromSeconds(runtime.LeaseSeconds));
        if (lease.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(lease.Error);
        }

        Guid token = lease.Value;
        Result<string> requestId = AgentTurn.NormalizeRequestId(request.IdempotencyKey);
        if (requestId.IsFailure)
        {
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<MobileTurnResponse>(requestId.Error);
        }

        AgentTurn? existing = await store.GetTurnByRequestIdAsync(
            conversation.Id,
            requestId.Value,
            cancellationToken);
        if (existing is not null)
        {
            Result fingerprint = existing.EnsureFingerprint(request.Message);
            if (fingerprint.IsFailure)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<MobileTurnResponse>(fingerprint.Error);
            }

            if (existing.Status == TurnStatus.Completed)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return new MobileTurnResponse(
                    existing.Id,
                    conversation.Id,
                    existing.Status.ToString(),
                    existing.AssistantText ?? string.Empty,
                    true,
                    null,
                    null);
            }

            if (existing.Status == TurnStatus.Failed)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<MobileTurnResponse>(
                    Error.Problem(existing.ErrorCode ?? "Assistant.TurnFailed", existing.ErrorMessage ?? "Turn failed"));
            }

            Result indeterminate = existing.Fail(
                "indeterminate_turn",
                "Previous request state is indeterminate; check the cart and send a new request.",
                409,
                now);
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return indeterminate.IsFailure
                ? Result.Failure<MobileTurnResponse>(indeterminate.Error)
                : Result.Failure<MobileTurnResponse>(AssistantErrors.IdempotencyConflict);
        }

        Result<AgentTurn> started = AgentTurn.Start(
            conversation.Id,
            requestId.Value,
            request.Message,
            token,
            now);
        if (started.IsFailure)
        {
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<MobileTurnResponse>(started.Error);
        }

        AgentTurn turn = started.Value;
        Result<ConversationMessage> userMessage = ConversationMessage.Write(
            conversation.Id,
            MessageRole.User,
            request.Message,
            now,
            turn.Id);
        if (userMessage.IsFailure)
        {
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<MobileTurnResponse>(userMessage.Error);
        }

        store.AddTurn(turn);
        store.AddMessage(userMessage.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            Result providerBudget = await rateLimiter.ReserveProviderAsync(cancellationToken);
            if (providerBudget.IsFailure)
            {
                turn.Fail("rate_limit", providerBudget.Error.Description, 429, clock.UtcNow, 30);
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<MobileTurnResponse>(providerBudget.Error);
            }

            IReadOnlyList<CustomerMemory> memories = await store.ListActiveMemoriesAsync(
                conversation.CustomerId,
                conversation.StoreId,
                clock.UtcNow,
                runtime.MemoryContextLimit,
                cancellationToken);
            IReadOnlyList<ConversationMessage> history = await store.ListMessagesForConversationAsync(
                conversation.Id,
                runtime.MaxHistoryMessages + 20,
                cancellationToken);

            if (history.Count > runtime.MaxHistoryMessages)
            {
                IReadOnlyList<ConversationMessage> older = history.Take(history.Count - runtime.MaxHistoryMessages).ToArray();
                string summary = ContextBuilder.CompactSummary(older);
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    conversation.SetSummary(summary, older[^1].Id, clock.UtcNow);
                }
            }

            var messages = ContextBuilder.Build(
                conversation,
                memories,
                history.TakeLast(runtime.MaxHistoryMessages).ToArray(),
                request.Message,
                runtime.MaxHistoryMessages).ToList();

            var evidence = new ClaimEvidence(false, false, false, false, false);
            int toolCalls = 0;
            DateTime deadline = clock.UtcNow.AddSeconds(runtime.TurnDeadlineSeconds);
            string reply = string.Empty;
            bool stopLoop = false;

            for (int round = 0; round < runtime.MaxRounds && !stopLoop; round++)
            {
                if (clock.UtcNow >= deadline)
                {
                    turn.Fail("deadline", "Turn deadline exceeded.", 408, clock.UtcNow);
                    break;
                }

                conversation.RenewLease(token, clock.UtcNow);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                TimeSpan remaining = deadline - clock.UtcNow;
                Result<LlmCompletion> completion = await llm.CompleteAsync(
                    messages,
                    tools.Schemas,
                    remaining,
                    cancellationToken);
                if (completion.IsFailure)
                {
                    turn.Fail("provider_error", completion.Error.Description, 503, clock.UtcNow);
                    break;
                }

                LlmCompletion model = completion.Value;
                if (model.ToolCalls.Count == 0)
                {
                    reply = claimGuard.Sanitize(request.Message, model.Content ?? string.Empty, evidence);
                    turn.Complete(reply, clock.UtcNow);
                    break;
                }

                messages.Add(new LlmChatMessage("assistant", model.Content ?? string.Empty));
                foreach (LlmToolCall call in model.ToolCalls)
                {
                    if (++toolCalls > runtime.MaxToolCalls)
                    {
                        turn.Fail("tool_budget", "Tool call budget exceeded for this turn.", 429, clock.UtcNow);
                        stopLoop = true;
                        break;
                    }

                    if (!tools.IsKnown(call.Name))
                    {
                        Result<ConversationMessage> denied = ConversationMessage.WriteTool(
                            conversation.Id,
                            turn.Id,
                            call.Id,
                            call.Name,
                            call.ArgumentsJson,
                            """{"success":false,"error":"unknown_tool"}""",
                            clock.UtcNow);
                        if (denied.IsSuccess)
                        {
                            store.AddMessage(denied.Value);
                        }

                        messages.Add(new LlmChatMessage("tool", """{"success":false,"error":"unknown_tool"}""", call.Id, call.Name));
                        continue;
                    }

                    Result scopeAgain = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
                    if (scopeAgain.IsFailure)
                    {
                        turn.Fail("scope_denied", scopeAgain.Error.Description, 403, clock.UtcNow);
                        stopLoop = true;
                        break;
                    }

                    Result<AssistantToolResult> executed = await tools.ExecuteAsync(
                        call.Name,
                        call.ArgumentsJson,
                        new AssistantToolScope(
                            request.UserId,
                            request.CustomerId,
                            request.StoreId,
                            turn.Id,
                            request.Bearer),
                        cancellationToken);

                    string resultJson = executed.IsSuccess
                        ? executed.Value.ResultJson
                        : $$"""{"success":false,"error":"{{executed.Error.Code}}"}""";

                    Result<ConversationMessage> toolMessage = ConversationMessage.WriteTool(
                        conversation.Id,
                        turn.Id,
                        call.Id,
                        call.Name,
                        call.ArgumentsJson,
                        resultJson,
                        clock.UtcNow);
                    if (toolMessage.IsSuccess)
                    {
                        store.AddMessage(toolMessage.Value);
                    }

                    if (executed.IsSuccess)
                    {
                        evidence = AccumulateEvidence(evidence, executed.Value);
                    }

                    messages.Add(new LlmChatMessage("tool", resultJson, call.Id, call.Name));
                    conversation.RenewLease(token, clock.UtcNow);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
            }

            if (turn.Status == TurnStatus.Running)
            {
                reply = claimGuard.Sanitize(
                    request.Message,
                    reply.Length == 0 ? "A complete reply is not ready yet." : reply,
                    evidence);
                turn.Complete(reply, clock.UtcNow);
            }

            if (turn.Status == TurnStatus.Completed && !string.IsNullOrWhiteSpace(turn.AssistantText))
            {
                Result<ConversationMessage> assistantMessage = ConversationMessage.Write(
                    conversation.Id,
                    MessageRole.Assistant,
                    turn.AssistantText,
                    clock.UtcNow,
                    turn.Id);
                if (assistantMessage.IsSuccess)
                {
                    store.AddMessage(assistantMessage.Value);
                }
            }

            conversation.Touch(clock.UtcNow);
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (turn.Status == TurnStatus.Failed)
            {
                return Result.Failure<MobileTurnResponse>(
                    Error.Problem(turn.ErrorCode ?? "Assistant.TurnFailed", turn.ErrorMessage ?? "Turn failed"));
            }

            return new MobileTurnResponse(
                turn.Id,
                conversation.Id,
                turn.Status.ToString(),
                turn.AssistantText ?? string.Empty,
                false,
                null,
                null);
        }
        catch
        {
            turn.Fail("unexpected", "پردازش پیام با خطا متوقف شد.", 500, clock.UtcNow);
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    private static ClaimEvidence AccumulateEvidence(ClaimEvidence current, AssistantToolResult tool)
    {
        bool cart = current.CartMutated || tool.Name is "add_to_cart" or "remove_from_cart";
        bool order = current.OrderPlaced;
        bool price = current.HasPriceEvidence
            || tool.Name is "search_products" or "get_cart" or "get_recent_orders"
            || tool.ResultJson.Contains("price", StringComparison.OrdinalIgnoreCase);
        bool stock = current.HasStockEvidence
            || tool.Name is "search_products"
            || tool.ResultJson.Contains("stock", StringComparison.OrdinalIgnoreCase)
            || tool.ResultJson.Contains("inStock", StringComparison.OrdinalIgnoreCase);
        bool offer = current.HasOfferEvidence
            || tool.ResultJson.Contains("discount", StringComparison.OrdinalIgnoreCase)
            || tool.ResultJson.Contains("offer", StringComparison.OrdinalIgnoreCase);
        return new ClaimEvidence(cart, order, price, stock, offer);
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
        return new MobileHistoryResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            messages
                .Where(item => item.Role is MessageRole.User or MessageRole.Assistant)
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
