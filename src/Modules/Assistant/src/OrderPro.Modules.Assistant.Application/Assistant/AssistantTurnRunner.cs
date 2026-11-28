using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal sealed class AssistantTurnRunner(
    IAssistantRepository store,
    ICustomerStoreAccess customers,
    IRuntimeSettingsClient runtimeSettings,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IAssistantLlmClient llm,
    IAssistantToolRegistry tools,
    IAssistantRateLimiter rateLimiter,
    IClaimGuard claimGuard,
    IAssistantAnalytics analytics,
    IAssistantOutbound outbound,
    AssistantRuntimeOptions runtimeOptions) : IAssistantTurnRunner
{
    private static readonly HashSet<string> CartTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "add_to_cart",
        "remove_from_cart",
        "reorder_to_cart",
        "fill_cart_from_history",
        "fill_shelf_from_filters",
        "apply_personalized_offer",
        "apply_visit_draft_to_cart"
    };

    public async Task<Result<AssistantTurnOutcome>> RunAsync(
        AssistantTurnRequest request,
        CancellationToken cancellationToken)
    {
        if (!await runtimeSettings.GetBoolAsync("ASSISTANT_ENABLED", true, cancellationToken))
        {
            return Result.Failure<AssistantTurnOutcome>(AssistantErrors.Disabled);
        }

        Result access = await customers.EnsureAccessibleAsync(
            request.CustomerId,
            request.StoreId,
            request.Bearer,
            cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<AssistantTurnOutcome>(access.Error);
        }

        if (!llm.IsConfigured)
        {
            return Result.Failure<AssistantTurnOutcome>(AssistantErrors.ProviderUnavailable);
        }

        Result budget = await rateLimiter.ReserveTurnAsync(request.UserId, request.CustomerId, cancellationToken);
        if (budget.IsFailure)
        {
            return Result.Failure<AssistantTurnOutcome>(budget.Error);
        }

        DateTime now = clock.UtcNow;
        Conversation? conversation = request.ConversationId == Guid.Empty
            ? null
            : await store.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null && request.CreateConversationIfMissing)
        {
            conversation = await store.GetOpenConversationAsync(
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
                store.AddConversation(conversation);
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
                return Result.Failure<AssistantTurnOutcome>(fingerprint.Error);
            }

            if (existing.Status == TurnStatus.Completed)
            {
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Completed(existing, conversation, replayed: true);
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

        store.AddTurn(turn);
        store.AddMessage(userMessage.Value);
        if (string.IsNullOrWhiteSpace(conversation.Title))
        {
            conversation.SetTitle(request.Message, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        string claimMode = await runtimeSettings.GetStringAsync("ASSISTANT_CLAIM_GUARD", "enforce", cancellationToken);
        int llmTimeoutSeconds = ClampLlmSeconds(
            await runtimeSettings.GetIntAsync("LLM_TIMEOUT_SECONDS", runtime.TimeoutSeconds, cancellationToken));
        int turnDeadlineSeconds = ClampLlmSeconds(
            await runtimeSettings.GetIntAsync(
                "ASSISTANT_TURN_DEADLINE_SECONDS",
                runtime.TurnDeadlineSeconds,
                cancellationToken));

        try
        {
            Result providerBudget = await rateLimiter.ReserveProviderAsync(cancellationToken);
            if (providerBudget.IsFailure)
            {
                turn.Fail("rate_limit", providerBudget.Error.Description, 429, clock.UtcNow, 30);
                conversation.ReleaseLease(token);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<AssistantTurnOutcome>(providerBudget.Error);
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

            var evidence = new ClaimEvidence(false, false, false, false, false);
            int toolCalls = 0;
            bool addAttempted = false;
            string addFailure = string.Empty;
            var cartAttempts = new List<CartToolAttempt>();
            string? cartReadJson = null;
            string? financeJson = null;
            string? searchJson = null;
            string? providerTrace = null;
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

                Result<LlmCompletion> completion = await llm.CompleteAsync(
                    messages,
                    tools.Schemas,
                    callTimeout,
                    cancellationToken);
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
                    providerTrace = ProviderObservation.From(trace, turn.Id, fallback: true);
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
                            store.AddMessage(denied.Value);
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
                        new AssistantToolScope(
                            request.UserId,
                            request.CustomerId,
                            request.StoreId,
                            turn.Id,
                            request.Bearer),
                        cancellationToken);

                    string resultJson = executed.IsSuccess
                        ? executed.Value.ResultJson
                        : JsonSerializer.Serialize(new
                        {
                            success = false,
                            error = executed.Error.Code,
                            detail = executed.Error.Description
                        });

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

                    messages.Add(new LlmChatMessage("tool", resultJson, call.Id, call.Name));
                    conversation.RenewLease(token, clock.UtcNow);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
            }

            if (turn.Status == TurnStatus.Running && string.IsNullOrWhiteSpace(reply))
            {
                TimeSpan remaining = deadline - clock.UtcNow;
                if (remaining > TimeSpan.Zero)
                {
                    Result<LlmCompletion> closing = await llm.CompleteAsync(
                        messages,
                        [],
                        remaining < TimeSpan.FromSeconds(llmTimeoutSeconds)
                            ? remaining
                            : TimeSpan.FromSeconds(llmTimeoutSeconds),
                        cancellationToken);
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
                    store.AddMessage(assistantMessage.Value);
                }
            }

            if (orderPlaced)
            {
                _ = await outbound.NotifyOrderPlacedAsync(request.UserId, orderText, request.Bearer, cancellationToken);
            }

            conversation.Touch(clock.UtcNow);
            conversation.ReleaseLease(token);
            providerTrace ??= ProviderObservation.From(llm.LastTrace, turn.Id, fallback: false);
            turn.RecordProvider(providerTrace);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (turn.Status == TurnStatus.Failed)
            {
                return Result.Failure<AssistantTurnOutcome>(
                    Error.Problem(turn.ErrorCode ?? "Assistant.TurnFailed", turn.ErrorMessage ?? "Turn failed"));
            }

            return Completed(turn, conversation, replayed: false);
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
    }

    private static bool IsCampaignTool(string name) =>
        string.Equals(name, "list_personalized_offers", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "generate_personalized_offers", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "get_sales_policy_summary", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "get_daily_briefing", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "detect_sales_opportunities", StringComparison.OrdinalIgnoreCase);

    private static int ClampLlmSeconds(int seconds) => Math.Clamp(seconds, 5, 180);

    private static AssistantTurnOutcome Completed(AgentTurn turn, Conversation conversation, bool replayed) =>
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
            turn.ProviderTrace);

    private static ClaimEvidence AccumulateEvidence(ClaimEvidence current, AssistantToolResult tool)
    {
        bool cart = current.CartMutated || CartTools.Contains(tool.Name) && tool.Success;
        bool order = current.OrderPlaced || string.Equals(tool.Name, "place_order", StringComparison.OrdinalIgnoreCase);
        bool price = current.HasPriceEvidence
            || tool.Name is "search_products" or "browse_catalog" or "get_product_prices"
                or "get_cart" or "get_recent_orders" or "get_order_items" or "check_availability"
                or "list_personalized_offers"
            || tool.ResultJson.Contains("price", StringComparison.OrdinalIgnoreCase);
        bool stock = current.HasStockEvidence
            || tool.Name is "search_products" or "browse_catalog" or "check_availability" or "list_incoming_stock"
            || tool.ResultJson.Contains("stock", StringComparison.OrdinalIgnoreCase)
            || tool.ResultJson.Contains("inStock", StringComparison.OrdinalIgnoreCase);
        bool offer = current.HasOfferEvidence
            || tool.Name.Contains("offer", StringComparison.OrdinalIgnoreCase)
            || tool.ResultJson.Contains("discount", StringComparison.OrdinalIgnoreCase)
            || tool.ResultJson.Contains("offer", StringComparison.OrdinalIgnoreCase);
        return new ClaimEvidence(cart, order, price, stock, offer);
    }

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
}
