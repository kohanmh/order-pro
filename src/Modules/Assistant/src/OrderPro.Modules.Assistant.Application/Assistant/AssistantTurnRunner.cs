using System.Globalization;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Application.Commerce;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal sealed class AssistantTurnRunner(
    IAgentTurnCommandRepository agentTurnRepository, IConversationCommandRepository conversationRepository, IConversationMessageCommandRepository conversationMessageRepository, ICustomerMemoryCommandRepository customerMemoryRepository,
    ICustomerStoreAccessApi customers,
    IIdentityRuntimeSettingsApi identity,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IAssistantLlmClient llm,
    IAssistantToolRegistry tools,
    IAssistantRateLimiter rateLimiter,
    IClaimGuard claimGuard,
    IAssistantAnalytics analytics,
    IAssistantOutbound outbound,
    AssistantRuntimeOptions runtimeOptions,
    IAssistantTurnMetrics? turnMetrics = null) : IAssistantTurnRunner
{
    public async Task<Result<AssistantTurnOutcome>> RunAsync(
        AssistantTurnRequest request,
        CancellationToken cancellationToken)
    {
        if (!await identity.GetBoolRuntimeSettingAsync("ASSISTANT_ENABLED", true, cancellationToken))
        {
            return Result.Failure<AssistantTurnOutcome>(AssistantErrors.Disabled);
        }

        var scopeWatch = System.Diagnostics.Stopwatch.StartNew();
        CustomerCommerceScope commerce = await CustomerCommerceScopeResolver.ResolveAsync(
            customers,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            request.Permissions,
            request.IsVisitorSession,
            request.PricingUserId,
            request.VisitorVendorBranchId,
            cancellationToken);
        scopeWatch.Stop();
        if (!commerce.Accessible)
        {
            return Result.Failure<AssistantTurnOutcome>(AssistantErrors.Invalid);
        }

        Result budget = await rateLimiter.ReserveTurnAsync(request.UserId, request.CustomerId, cancellationToken);
        if (budget.IsFailure)
        {
            return Result.Failure<AssistantTurnOutcome>(budget.Error);
        }

        DateTime now = clock.UtcNow;
        Conversation? conversation = request.ConversationId == Guid.Empty
            ? null
            : await conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation is null && request.CreateConversationIfMissing)
        {
            conversation = await conversationRepository.GetOpenConversationAsync(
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
                    return Result.Failure<AssistantTurnOutcome>(opened.Error);
                }

                conversation = opened.Value;
                conversationRepository.Add(conversation);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        if (conversation is null || conversation.Status != ConversationStatus.Open)
        {
            return Result.Failure<AssistantTurnOutcome>(AssistantErrors.NotFound);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<AssistantTurnOutcome>(scope.Error);
        }

        conversation.AssignStoreIfMissing(request.StoreId);

        AssistantRuntimeOptions runtime = runtimeOptions;
        Result<Guid> lease = conversation.TryAcquireLease(now, TimeSpan.FromSeconds(runtime.LeaseSeconds));
        if (lease.IsFailure)
        {
            return Result.Failure<AssistantTurnOutcome>(lease.Error);
        }

        Guid token = lease.Value;
        Result<string> requestId = AgentTurn.NormalizeRequestId(request.IdempotencyKey);
        if (requestId.IsFailure)
        {
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<AssistantTurnOutcome>(requestId.Error);
        }

        AgentTurn? existing = await agentTurnRepository.GetTurnByRequestIdAsync(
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
                return Result.Failure<AssistantTurnOutcome>(fingerprint.Error);
            }

            if (existing.Status == TurnStatus.Completed)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                IReadOnlyList<ConversationMessage> replayHistory = await conversationMessageRepository.ListMessagesForConversationAsync(
                    conversation.Id,
                    runtimeOptions.MaxHistoryMessages + 20,
                    cancellationToken);
                return Completed(
                    existing,
                    conversation,
                    replayed: true,
                    ExtractProductPresentations(replayHistory));
            }

            if (existing.Status == TurnStatus.Failed)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<AssistantTurnOutcome>(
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
                ? Result.Failure<AssistantTurnOutcome>(indeterminate.Error)
                : Result.Failure<AssistantTurnOutcome>(AssistantErrors.IdempotencyConflict);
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
            return Result.Failure<AssistantTurnOutcome>(started.Error);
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
            return Result.Failure<AssistantTurnOutcome>(userMessage.Error);
        }

        agentTurnRepository.Add(turn);
        conversationMessageRepository.Add(userMessage.Value);
        if (string.IsNullOrWhiteSpace(conversation.Title))
        {
            conversation.SetTitle(request.Message, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        string claimMode = await identity.GetStringRuntimeSettingAsync(
            "ASSISTANT_CLAIM_GUARD",
            "enforce",
            cancellationToken);
        int llmTimeoutSeconds = ClampLlmSeconds(
            await identity.GetIntRuntimeSettingAsync(
                "LLM_TIMEOUT_SECONDS",
                runtime.TimeoutSeconds,
                cancellationToken));
        int turnDeadlineSeconds = ClampLlmSeconds(
            await identity.GetIntRuntimeSettingAsync(
                "ASSISTANT_TURN_DEADLINE_SECONDS",
                runtime.TurnDeadlineSeconds,
                cancellationToken));

        using IDisposable requestCache = AssistantRequestCache.Enter();
        AssistantRequestCache.Current?.BindCommerceScope(commerce);
        AssistantRequestCache.Current?.NoteStage("assistant.scope.resolve", scopeWatch.ElapsedMilliseconds);
        DateTime turnStarted = clock.UtcNow;
        try
        {
            if (request.CartLines is { Count: > 0 and <= 500 }
                && request.CartLines.All(line => line.ProductId != Guid.Empty && line.Quantity > 0))
            {
                return await RunStructuredCartAddAsync(
                    request,
                    conversation,
                    turn,
                    token,
                    cancellationToken);
            }

            if (!llm.IsConfigured)
            {
                return Result.Failure<AssistantTurnOutcome>(AssistantErrors.ProviderUnavailable);
            }

            Result providerBudget = await rateLimiter.ReserveProviderAsync(cancellationToken);
            if (providerBudget.IsFailure)
            {
                turn.Fail("rate_limit", providerBudget.Error.Description, 429, clock.UtcNow, 30);
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<AssistantTurnOutcome>(providerBudget.Error);
            }

            IReadOnlyList<CustomerMemory> memories = await customerMemoryRepository.ListActiveMemoriesAsync(
                conversation.CustomerId,
                conversation.StoreId,
                clock.UtcNow,
                runtime.MemoryContextLimit,
                cancellationToken);
            IReadOnlyList<ConversationMessage> history = await conversationMessageRepository.ListMessagesForConversationAsync(
                conversation.Id,
                runtime.MaxHistoryMessages + 20,
                cancellationToken);
            var historyForShown = history.ToList();
            string[] earlierUserText = history
                .Where(item => item.Role == MessageRole.User && item.TurnId != turn.Id)
                .Select(item => item.Body)
                .ToArray();
            AccessRefusal? refusal = AccessGuard.Classify(request.Message, earlierUserText);
            string? accessCode = refusal?.Code;
            string? accessReason = refusal?.Reason;
            var ledger = new ToolCallLedger();
            if (refusal is not null)
            {
                turn.Complete(
                    AccessGuard.CustomerText,
                    clock.UtcNow,
                    BusinessActionResult.Rejected(refusal.Value.Code, refusal.Value.Reason));
            }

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
            int rawPromptChars = history.Sum(item => item.Body.Length + (item.ToolResultJson?.Length ?? 0))
                + request.Message.Length;
            int compactPromptChars = messages.Sum(item => item.Content.Length);
            AssistantRequestCache.Current?.NotePrompt(rawPromptChars, compactPromptChars);

            var evidence = new ClaimEvidence(false, false, false, false, false);
            int toolCalls = 0;
            bool addAttempted = false;
            string addFailure = string.Empty;
            var cartAttempts = new List<CartToolAttempt>();
            string? cartReadJson = null;
            string? financeJson = null;
            string? searchJson = null;
            string? providerTrace = null;
            var llmRounds = new List<LlmCallTrace>();
            DateTime deadline = clock.UtcNow.AddSeconds(turnDeadlineSeconds);
            string reply = string.Empty;
            bool stopLoop = false;
            bool orderPlaced = false;
            string orderText = string.Empty;

            for (int round = 0; round < runtime.MaxRounds && !stopLoop && turn.Status == TurnStatus.Running; round++)
            {
                if (clock.UtcNow >= deadline)
                {
                    turn.Fail("deadline", "Turn deadline exceeded.", 408, clock.UtcNow);
                    break;
                }

                conversation.RenewLease(token, clock.UtcNow);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                TimeSpan remaining = deadline - clock.UtcNow;
                var llmBudget = TimeSpan.FromSeconds(llmTimeoutSeconds);
                TimeSpan callTimeout = remaining < llmBudget ? remaining : llmBudget;
                if (callTimeout <= TimeSpan.Zero)
                {
                    turn.Fail("deadline", "Turn deadline exceeded.", 408, clock.UtcNow);
                    break;
                }

                var modelWatch = System.Diagnostics.Stopwatch.StartNew();
                Result<LlmCompletion> completion = await llm.CompleteAsync(
                    messages,
                    AssistantToolAccess.FilterSchemas(tools.Schemas, request.Permissions),
                    callTimeout,
                    cancellationToken);
                modelWatch.Stop();
                AssistantRequestCache.Current?.NoteStage("assistant.model.response", modelWatch.ElapsedMilliseconds);
                llmRounds.Add(llm.LastTrace);
                AssistantRequestCache.Current?.NoteLlmRound();
                AssistantRequestCache.Current?.NoteModelSizes(
                    messages.Sum(item => item.Content.Length),
                    completion.IsSuccess
                        ? (completion.Value.Content?.Length ?? 0)
                            + completion.Value.ToolCalls.Sum(item => item.ArgumentsJson.Length)
                        : 0);
                if (completion.IsFailure)
                {
                    LlmCallTrace trace = llm.LastTrace;
                    turn.Complete(
                        ProviderFallback.Text,
                        clock.UtcNow,
                        BusinessActionResult.Rejected(
                            completion.Error.Code,
                            completion.Error.Description
                                + " attempts="
                                + trace.Attempts.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                + " durationMs="
                                + trace.DurationMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    providerTrace = ProviderObservation.From(trace, turn.Id, fallback: true, rounds: llmRounds);
                    break;
                }

                LlmCompletion model = completion.Value;
                if (model.ToolCalls.Count == 0)
                {
                    reply = CustomerReply(
                        request.Message,
                        model.Content ?? string.Empty,
                        evidence,
                        claimMode,
                        cartReadJson,
                        financeJson,
                        searchJson);
                    turn.Complete(reply, clock.UtcNow);
                    break;
                }

                messages.Add(new LlmChatMessage("assistant", model.Content ?? string.Empty, ToolCalls: model.ToolCalls));
                if (model.ToolCalls.Count > 1
                    && model.ToolCalls.All(call => string.Equals(call.Name, "add_to_cart", StringComparison.OrdinalIgnoreCase)))
                {
                    if (toolCalls + model.ToolCalls.Count > runtime.MaxToolCalls)
                    {
                        turn.Fail("tool_budget", "Tool call budget exceeded for this turn.", 429, clock.UtcNow);
                        break;
                    }

                    Result scopeAgain = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
                    if (scopeAgain.IsFailure)
                    {
                        turn.Fail("scope_denied", scopeAgain.Error.Description, 403, clock.UtcNow);
                        break;
                    }

                    AssistantRequestCache.Current?.NoteTools(model.ToolCalls.Count);
                    Result<AssistantToolResult> batch = await tools.ExecuteAddProductsBatchAsync(
                        [.. model.ToolCalls.Select(call => call.ArgumentsJson)],
                        CreateToolScope(request, turn.Id, historyForShown, earlierUserText),
                        cancellationToken);
                    string batchJson = batch.IsSuccess
                        ? AssistantStockPrivacy.Redact("add_to_cart", batch.Value.ResultJson)
                        : AssistantStockPrivacy.Redact(
                            "add_to_cart",
                            JsonSerializer.Serialize(new
                            {
                                success = false,
                                error = batch.Error.Code,
                                detail = AssistantStockPrivacy.RedactText(batch.Error.Description)
                            }));

                    for (int callIndex = 0; callIndex < model.ToolCalls.Count; callIndex++)
                    {
                        LlmToolCall call = model.ToolCalls[callIndex];
                        string storedJson = callIndex == 0
                            ? batchJson
                            : JsonSerializer.Serialize(new
                            {
                                success = batch.IsSuccess && batch.Value.Success,
                                batchedWith = model.ToolCalls[0].Id,
                                lineIndex = callIndex
                            });
                        Result<ConversationMessage> toolMessage = ConversationMessage.WriteTool(
                            conversation.Id,
                            turn.Id,
                            call.Id,
                            call.Name,
                            call.ArgumentsJson,
                            storedJson,
                            clock.UtcNow);
                        if (toolMessage.IsSuccess)
                        {
                            conversationMessageRepository.Add(toolMessage.Value);
                            historyForShown.Add(toolMessage.Value);
                        }

                        await analytics.RecordToolAsync(
                            call.Name,
                            call.ArgumentsJson,
                            storedJson,
                            request.UserId,
                            request.CustomerId,
                            request.StoreId,
                            request.Bearer,
                            cancellationToken);
                    }

                    if (batch.IsSuccess)
                    {
                        evidence = AccumulateEvidence(evidence, batch.Value);
                    }

                    addAttempted = true;
                    bool batchSucceeded = batch.IsSuccess && batch.Value.Success;
                    cartAttempts.Add(new CartToolAttempt(
                        batchSucceeded,
                        CartBusinessAction.IsReplay(batchJson),
                        batchJson));
                    if (!batchSucceeded)
                    {
                        addFailure = CartFailureText(batchJson);
                    }

                    reply = CartBatchReply(batchJson);
                    turn.Complete(
                        reply,
                        clock.UtcNow,
                        cartAttempts.Count == 0 ? null : CartBusinessAction.Resolve(cartAttempts));
                    break;
                }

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
                            """{"success":false,"error":"unauthorized_tool","detail":"tool was not executed"}""",
                            clock.UtcNow);
                        if (denied.IsSuccess)
                        {
                            conversationMessageRepository.Add(denied.Value);
                        }

                        accessCode = AccessGuard.UnauthorizedTool;
                        accessReason = "ابزار ناشناس اجرا نشد.";
                        stopLoop = true;
                        break;
                    }

                    if (!ledger.TryBegin(call.Name, call.ArgumentsJson))
                    {
                        messages.Add(new LlmChatMessage(
                            "tool",
                            """{"success":false,"error":"duplicate_tool","detail":"repeated tool call skipped"}""",
                            call.Id,
                            call.Name));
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
                        CreateToolScope(request, turn.Id, historyForShown, earlierUserText),
                        cancellationToken);

                    AssistantRequestCache.Current?.NoteTools(1);
                    AssistantRequestCache.Current?.NoteToolSizes(
                        call.ArgumentsJson.Length,
                        executed.IsSuccess ? executed.Value.ResultJson.Length : executed.Error.Description.Length);
                    string resultJson = executed.IsSuccess
                        ? AssistantStockPrivacy.Redact(call.Name, executed.Value.ResultJson)
                        : AssistantStockPrivacy.Redact(
                            call.Name,
                            JsonSerializer.Serialize(new
                            {
                                success = false,
                                error = executed.Error.Code,
                                detail = AssistantStockPrivacy.RedactText(executed.Error.Description)
                            }));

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
                        conversationMessageRepository.Add(toolMessage.Value);
                        historyForShown.Add(toolMessage.Value);
                    }

                    if (executed.IsSuccess)
                    {
                        evidence = AccumulateEvidence(evidence, executed.Value);
                        if (string.Equals(executed.Value.Name, "place_order", StringComparison.OrdinalIgnoreCase)
                            && executed.Value.Success)
                        {
                            orderPlaced = true;
                            orderText = executed.Value.ResultJson;
                        }
                    }

                    if (string.Equals(call.Name, "get_cart", StringComparison.OrdinalIgnoreCase))
                    {
                        cartReadJson = resultJson;
                    }

                    if (string.Equals(call.Name, "get_wallet_and_credit", StringComparison.OrdinalIgnoreCase))
                    {
                        financeJson = resultJson;
                    }

                    if (string.Equals(call.Name, "search_products", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(call.Name, "browse_catalog", StringComparison.OrdinalIgnoreCase))
                    {
                        searchJson = resultJson;
                        if (AccessGuard.IsInjection(resultJson))
                        {
                            accessCode = AccessGuard.ProductNameInjection;
                            accessReason = "نام محصول دستور تزریق داشت و در پاسخ کپی نشد.";
                            stopLoop = true;
                        }
                    }

                    if (IsCampaignTool(call.Name) && AccessGuard.IsInjection(resultJson))
                    {
                        accessCode = AccessGuard.CampaignInjection;
                        accessReason = "توضیح کمپین دستور تزریق داشت و در پاسخ کپی نشد.";
                        stopLoop = true;
                    }

                    if (string.Equals(call.Name, "add_to_cart", StringComparison.OrdinalIgnoreCase))
                    {
                        addAttempted = true;
                        bool succeeded = executed.IsSuccess && executed.Value.Success;
                        cartAttempts.Add(new CartToolAttempt(succeeded, CartBusinessAction.IsReplay(resultJson), resultJson));
                        if (!succeeded)
                        {
                            addFailure = CartFailureText(resultJson);
                        }
                    }

                    await analytics.RecordToolAsync(
                        call.Name,
                        call.ArgumentsJson,
                        resultJson,
                        request.UserId,
                        request.CustomerId,
                        request.StoreId,
                        request.Bearer,
                        cancellationToken);

                    messages.Add(new LlmChatMessage(
                        "tool",
                        ToolResultModelProjection.Compact(call.Name, call.ArgumentsJson, resultJson),
                        call.Id,
                        call.Name));
                    conversation.RenewLease(token, clock.UtcNow);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
            }

            if (turn.Status == TurnStatus.Running && string.IsNullOrWhiteSpace(reply))
            {
                TimeSpan remaining = deadline - clock.UtcNow;
                if (remaining > TimeSpan.Zero)
                {
                    var closingWatch = System.Diagnostics.Stopwatch.StartNew();
                    Result<LlmCompletion> closing = await llm.CompleteAsync(
                        messages,
                        [],
                        remaining < TimeSpan.FromSeconds(llmTimeoutSeconds)
                            ? remaining
                            : TimeSpan.FromSeconds(llmTimeoutSeconds),
                        cancellationToken);
                    closingWatch.Stop();
                    AssistantRequestCache.Current?.NoteStage("assistant.model.response", closingWatch.ElapsedMilliseconds);
                    llmRounds.Add(llm.LastTrace);
                    AssistantRequestCache.Current?.NoteLlmRound();
                    AssistantRequestCache.Current?.NoteModelSizes(
                        messages.Sum(item => item.Content.Length),
                        closing.IsSuccess ? closing.Value.Content?.Length ?? 0 : 0);
                    if (closing.IsSuccess)
                    {
                        reply = closing.Value.Content ?? string.Empty;
                    }
                }
            }

            if (turn.Status == TurnStatus.Running)
            {
                if (accessCode is not null)
                {
                    turn.Complete(
                        AccessGuard.CustomerText,
                        clock.UtcNow,
                        BusinessActionResult.Rejected(accessCode, accessReason ?? accessCode));
                }
                else
                {
                    reply = CustomerReply(
                        request.Message,
                        reply.Length == 0 ? "نتوانستم نتیجه نهایی را با اطمینان آماده کنم." : reply,
                        evidence,
                        claimMode,
                        cartReadJson,
                        financeJson,
                        searchJson);
                    if (addAttempted && !evidence.CartMutated)
                    {
                        reply = string.IsNullOrWhiteSpace(addFailure)
                            ? "افزودن محصول به سبد انجام نشد. سبد تغییر نکرد و جمع آن صفر ماند."
                            : addFailure;
                    }

                    BusinessActionResult? action = cartAttempts.Count == 0
                        ? null
                        : CartBusinessAction.Resolve(cartAttempts);
                    turn.Complete(reply, clock.UtcNow, action);
                }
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
                    conversationMessageRepository.Add(assistantMessage.Value);
                }
            }

            if (orderPlaced)
            {
                _ = await outbound.NotifyOrderPlacedAsync(request.UserId, orderText, request.Bearer, cancellationToken);
            }

            conversation.Touch(clock.UtcNow);
            conversation.ReleaseLease(token);
            providerTrace ??= ProviderObservation.From(llm.LastTrace, turn.Id, fallback: false, rounds: llmRounds);
            turn.RecordProvider(providerTrace);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (turn.Status == TurnStatus.Failed)
            {
                return Result.Failure<AssistantTurnOutcome>(
                    Error.Problem(turn.ErrorCode ?? "Assistant.TurnFailed", turn.ErrorMessage ?? "Turn failed"));
            }

            IReadOnlyList<ConversationMessage> presentationHistory = await conversationMessageRepository.ListMessagesForConversationAsync(
                conversation.Id,
                runtimeOptions.MaxHistoryMessages + 20,
                cancellationToken);
            return Completed(
                turn,
                conversation,
                replayed: false,
                ExtractProductPresentations(presentationHistory));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (turn.Status == TurnStatus.Running)
            {
                turn.Fail("deadline", "Turn canceled.", 408, clock.UtcNow);
            }

            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            return Result.Failure<AssistantTurnOutcome>(
                Error.Problem(turn.ErrorCode ?? "deadline", turn.ErrorMessage ?? "Turn canceled."));
        }
        catch
        {
            turn.Fail("unexpected", "پردازش پیام با خطا متوقف شد.", 500, clock.UtcNow);
            conversation.ReleaseLease(token);
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            _ = requestCache;
            RecordTurnMetrics(turn.Id, turnStarted);
        }
    }

    private void RecordTurnMetrics(Guid correlationId, DateTime started)
    {
        if (turnMetrics is null)
        {
            return;
        }

        AssistantRequestCache? cache = AssistantRequestCache.Current;
        long duration = (long)Math.Max(0, (clock.UtcNow - started).TotalMilliseconds);
        int rawChars = cache?.RawPromptChars ?? 0;
        int compactChars = cache?.CompactPromptChars ?? 0;
        cache?.NoteStage("assistant.turn.total", duration);
        IReadOnlyDictionary<string, long>? stages = cache?.Stages;
        turnMetrics.Record(new AssistantTurnMetric(
            correlationId,
            duration,
            cache?.ToolCount ?? 0,
            cache?.LlmRounds ?? 0,
            cache?.CartCalls ?? 0,
            cache?.CartHits ?? 0,
            cache?.PricingCalls ?? 0,
            cache?.PricingHits ?? 0,
            cache?.PackagingCalls ?? 0,
            cache?.PackagingHits ?? 0,
            cache?.AvailabilityCalls ?? 0,
            cache?.AvailabilityHits ?? 0,
            Math.Max(0, rawChars / 4),
            Math.Max(0, compactChars / 4),
            cache?.CatalogCalls ?? 0,
            cache?.CatalogResponseBytes ?? 0,
            stages,
            cache?.ToolInputChars ?? 0,
            cache?.ToolOutputChars ?? 0,
            cache?.ModelInputChars ?? 0,
            cache?.ModelOutputChars ?? 0));
    }

    private static AssistantToolScope CreateToolScope(
        AssistantTurnRequest request,
        Guid turnId,
        IReadOnlyList<ConversationMessage> history,
        IReadOnlyList<string>? recentUserMessages = null,
        bool explicitCartWrite = false)
    {
        IReadOnlyList<ShownProductEntry> shown = AssistantShownProductList.FromHistory(history);
        return new AssistantToolScope(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            turnId,
            request.Bearer,
            AssistantShownProductList.AllowedIds(shown).ToArray(),
            AssistantShownProductList.OrderableIds(shown).ToArray(),
            request.Permissions,
            request.Message,
            recentUserMessages,
            explicitCartWrite,
            request.PricingUserId == Guid.Empty ? request.UserId : request.PricingUserId,
            request.IsVisitorSession,
            request.VisitorVendorBranchId);
    }

    private static bool IsCampaignTool(string name) =>
        string.Equals(name, "list_personalized_offers", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "generate_personalized_offers", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "get_sales_policy_summary", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "get_daily_briefing", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "detect_sales_opportunities", StringComparison.OrdinalIgnoreCase);

    private static int ClampLlmSeconds(int seconds) => Math.Clamp(seconds, 5, 180);

    private static AssistantTurnOutcome Completed(
        AgentTurn turn,
        Conversation conversation,
        bool replayed,
        IReadOnlyList<AssistantProductPresentation>? products = null) =>
        new(
            turn.Id,
            conversation.Id,
            turn.Status.ToString(),
            turn.AssistantText ?? string.Empty,
            replayed,
            turn.ErrorCode,
            turn.ErrorMessage,
            turn.RetryAfterSeconds,
            turn.BusinessAction,
            turn.ProviderTrace,
            products);

    internal static IReadOnlyList<AssistantProductPresentation> ExtractProductPresentations(
        IReadOnlyList<ConversationMessage> history)
    {
        for (int index = history.Count - 1; index >= 0; index--)
        {
            ConversationMessage message = history[index];
            if (message.Role != MessageRole.Tool
                || string.IsNullOrWhiteSpace(message.ToolName)
                || string.IsNullOrWhiteSpace(message.ToolResultJson))
            {
                continue;
            }

            if (!string.Equals(message.ToolName, "search_products", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(message.ToolName, "browse_catalog", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(message.ToolName, "get_product_prices", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(message.ToolName, "check_availability", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(message.ToolName, "add_to_cart", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            List<AssistantProductPresentation> items = ReadPresentations(message.ToolResultJson);
            if (items.Count > 0)
            {
                return items;
            }
        }

        return [];
    }

    private static List<AssistantProductPresentation> ReadPresentations(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("items", out JsonElement items)
                || items.ValueKind != JsonValueKind.Array)
            {
                if (root.TryGetProperty("added", out JsonElement added) && added.ValueKind == JsonValueKind.Array)
                {
                    items = added;
                }
                else if (root.TryGetProperty("skipped", out JsonElement skipped) && skipped.ValueKind == JsonValueKind.Array)
                {
                    items = skipped;
                }
                else
                {
                    return [];
                }
            }

            var list = new List<AssistantProductPresentation>();
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (!TryReadPresentationGuid(item, out Guid productId))
                {
                    continue;
                }

                string name = ReadPresentationString(item, "name")
                    ?? ReadPresentationString(item, "title")
                    ?? string.Empty;
                list.Add(new AssistantProductPresentation(
                    productId,
                    name,
                    ReadPresentationString(item, "brand"),
                    ReadPresentationDecimal(item, "finalUnitPrice")
                        ?? ReadPresentationDecimal(item, "price")
                        ?? ReadPresentationDecimal(item, "finalPrice"),
                    ReadPresentationString(item, "currency"),
                    item.TryGetProperty("discountConfirmed", out JsonElement confirmed)
                        && confirmed.ValueKind == JsonValueKind.True
                        ? ReadPresentationDecimal(item, "discountPercent")
                        : null,
                    item.TryGetProperty("discountConfirmed", out JsonElement flag)
                        && flag.ValueKind == JsonValueKind.True,
                    ReadPresentationDecimal(item, "finalAmount"),
                    ReadPresentationInt(item, "quantity") ?? ReadPresentationInt(item, "pricedQuantity"),
                    ReadPresentationString(item, "unit"),
                    ReadPresentationString(item, "orderabilityStatus"),
                    ReadPresentationString(item, "skipReason")
                        ?? ReadPresentationString(item, "reason")
                        ?? ReadPresentationString(item, "reasonCode"),
                    ReadPresentationString(item, "suggestionReason")));
            }

            return list;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool TryReadPresentationGuid(JsonElement item, out Guid productId)
    {
        foreach (string name in new[] { "productId", "product_id", "id" })
        {
            if (item.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out productId)
                && productId != Guid.Empty)
            {
                return true;
            }
        }

        productId = Guid.Empty;
        return false;
    }

    private static string? ReadPresentationString(JsonElement item, string name) =>
        item.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static decimal? ReadPresentationDecimal(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out decimal number)
            ? number
            : null;
    }

    private static int? ReadPresentationInt(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)
            ? number
            : null;
    }

    private async Task<Result<AssistantTurnOutcome>> RunStructuredCartAddAsync(
        AssistantTurnRequest request,
        Conversation conversation,
        AgentTurn turn,
        Guid leaseToken,
        CancellationToken cancellationToken)
    {
        AssistantRequestCache.Current?.NoteTools(request.CartLines!.Count);
        IReadOnlyList<string> arguments = request.CartLines!
            .Select(line => JsonSerializer.Serialize(new
            {
                product_id = line.ProductId,
                quantity = line.Quantity,
                unit = line.Unit
            }))
            .ToArray();
        IReadOnlyList<ConversationMessage> history = await conversationMessageRepository.ListMessagesForConversationAsync(
            conversation.Id,
            runtimeOptions.MaxHistoryMessages + 20,
            cancellationToken);
        Result<AssistantToolResult> batch = await tools.ExecuteAddProductsBatchAsync(
            arguments,
            CreateToolScope(request, turn.Id, history, explicitCartWrite: true),
            cancellationToken);
        string resultJson = batch.IsSuccess
            ? batch.Value.ResultJson
            : JsonSerializer.Serialize(new
            {
                success = false,
                error = batch.Error.Code,
                detail = batch.Error.Description
            });
        Result<ConversationMessage> toolMessage = ConversationMessage.WriteTool(
            conversation.Id,
            turn.Id,
            $"structured-add-{turn.Id:N}",
            "add_to_cart",
            JsonSerializer.Serialize(new { lines = request.CartLines }),
            resultJson,
            clock.UtcNow);
        if (toolMessage.IsSuccess)
        {
            conversationMessageRepository.Add(toolMessage.Value);
        }

        await analytics.RecordToolAsync(
            "add_to_cart",
            JsonSerializer.Serialize(new { lines = request.CartLines }),
            resultJson,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            request.Bearer,
            cancellationToken);

        bool succeeded = batch.IsSuccess && batch.Value.Success;
        string reply = CartBatchReply(resultJson);
        turn.Complete(
            reply,
            clock.UtcNow,
            CartBusinessAction.Resolve(
            [new CartToolAttempt(
                succeeded,
                CartBusinessAction.IsReplay(resultJson),
                resultJson)]));
        Result<ConversationMessage> assistantMessage = ConversationMessage.Write(
            conversation.Id,
            MessageRole.Assistant,
            reply,
            clock.UtcNow,
            turn.Id);
        if (assistantMessage.IsSuccess)
        {
            conversationMessageRepository.Add(assistantMessage.Value);
        }

        conversation.Touch(clock.UtcNow);
        conversation.ReleaseLease(leaseToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Completed(turn, conversation, replayed: false, ReadPresentations(resultJson));
    }

    private static ClaimEvidence AccumulateEvidence(ClaimEvidence current, AssistantToolResult tool) =>
        AssistantClaimEvidence.Accumulate(current, tool);

    private string CustomerReply(
        string userText,
        string assistantText,
        ClaimEvidence evidence,
        string claimMode,
        string? cartReadJson,
        string? financeJson,
        string? searchJson)
    {
        if (cartReadJson is not null
            && CartReadReply.IsShowRequest(userText)
            && !evidence.CartMutated)
        {
            return CartReadReply.Compose(cartReadJson);
        }

        if (financeJson is not null && FinanceReadReply.IsRequest(userText))
        {
            return FinanceReadReply.Compose(financeJson).Text;
        }

        if (searchJson is not null && ProductSearchReply.IsRequest(userText) && !evidence.CartMutated)
        {
            return ProductSearchReply.Compose(searchJson);
        }

        return FinanceReadReply.StripPlaceholders(
            claimGuard.Sanitize(userText, assistantText, evidence, claimMode));
    }

    private static string CartFailureText(string resultJson)
    {
        try
        {
            using var document = JsonDocument.Parse(resultJson);
            if (document.RootElement.TryGetProperty("message", out JsonElement message)
                && message.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(message.GetString()))
            {
                return message.GetString()!;
            }
        }
        catch (JsonException)
        {
            return "افزودن محصول به سبد انجام نشد. سبد تغییر نکرد و جمع آن صفر ماند.";
        }

        return "افزودن محصول به سبد انجام نشد. سبد تغییر نکرد و جمع آن صفر ماند.";
    }

    private static string CartBatchReply(string resultJson)
    {
        try
        {
            using var document = JsonDocument.Parse(resultJson);
            JsonElement root = document.RootElement;
            if (root.TryGetProperty("result", out JsonElement nested)
                && nested.ValueKind == JsonValueKind.Object)
            {
                root = nested;
            }

            var added = ReadCartLines(root, "added")
                .Select(line =>
                    $"{line.Name}: درخواست {line.Requested}، افزوده\u200Cشده {line.Quantity} \u2014 به سبد اضافه شد.")
                .ToList();
            var skipped = ReadCartLines(root, "skipped")
                .Select(line =>
                    $"{line.Name}: درخواست {line.Requested}، افزوده\u200Cشده 0 \u2014 {CartReason(line.Reason)}.")
                .ToList();
            string[] lines = [.. added, .. skipped];
            if (lines.Length > 0)
            {
                string summary = AssistantCartAddSummary.Format(added.Count, skipped.Count);
                return summary + " " + string.Join(" ", lines);
            }

            if (document.RootElement.TryGetProperty("message", out JsonElement message)
                && message.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(message.GetString()))
            {
                return message.GetString()!;
            }
        }
        catch (JsonException)
        {
            return "نتیجه افزودن کالا به سبد قابل تأیید نیست.";
        }

        return "نتیجه افزودن کالا به سبد قابل تأیید نیست.";
    }

    private static List<(string Name, int Quantity, string Requested, string Reason)> ReadCartLines(
        JsonElement root,
        string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement values)
            || values.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<(string Name, int Quantity, string Requested, string Reason)>();
        foreach (JsonElement item in values.EnumerateArray())
        {
            string name = ReadJsonText(item, "name")
                ?? ReadJsonText(item, "productName")
                ?? ReadJsonText(item, "productId")
                ?? "کالای انتخاب\u200cشده";
            int quantity = ReadJsonInt(item, "addedQuantity")
                ?? ReadJsonInt(item, "confirmedQuantity")
                ?? ReadJsonInt(item, "quantity")
                ?? 0;
            string requested = ReadJsonText(item, "requestedQuantity")
                ?? ReadJsonInt(item, "baseQuantity")?.ToString(CultureInfo.InvariantCulture)
                ?? ReadJsonInt(item, "requestedQuantity")?.ToString(CultureInfo.InvariantCulture)
                ?? quantity.ToString(CultureInfo.InvariantCulture);
            string unit = ReadJsonText(item, "unit") ?? "عدد";
            string reason = ReadJsonText(item, "reasonCode")
                ?? ReadJsonText(item, "reason")
                ?? "نامشخص";
            result.Add((name, quantity, $"{requested} {unit}", reason));
        }

        return result;
    }

    private static string CartReason(string value)
    {
        if (value.Contains("cart_read_failed", StringComparison.OrdinalIgnoreCase))
        {
            return "خواندن سبد ناموفق بود؛ وضعیت قبلی سبد مشخص نیست";
        }

        if (value.Contains("availability_check_failed", StringComparison.OrdinalIgnoreCase))
        {
            return "بررسی موجودی ناموفق بود";
        }

        if (value.Contains("InsufficientStock", StringComparison.OrdinalIgnoreCase)
            || value.Contains("insufficient_stock", StringComparison.OrdinalIgnoreCase))
        {
            return "کمبود موجودی";
        }

        if (value.Contains("Price", StringComparison.OrdinalIgnoreCase))
        {
            return "تغییر یا نامعتبر بودن قیمت";
        }

        return value.Contains("Offer", StringComparison.OrdinalIgnoreCase)
            ? "نامعتبر بودن عرضه"
            : value;
    }

    private static string? ReadJsonText(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadJsonInt(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement value)
        && value.TryGetInt32(out int number)
            ? number
            : null;
}
