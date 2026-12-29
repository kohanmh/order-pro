using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Checkout;

public sealed class CheckoutProxyCommandHandlerTests
{
    private const string PaymentId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string DeliveryId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
    private const string OtherDeliveryId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
    private const string CustomerIdText = "dddddddd-dddd-dddd-dddd-dddddddddddd";
    private const string StoreIdText = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
    private const string BranchId = "ffffffff-ffff-ffff-ffff-ffffffffffff";

    [Fact]
    public async Task Confirm_rejects_missing_payment_without_calling_ordering()
    {
        CheckoutHarness harness = new();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(payment: null, delivery: DeliveryId)),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.PaymentMethodRequired, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
        Assert.Equal(0, harness.Work.Saves);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Confirm_rejects_invalid_payment_guid(string paymentId)
    {
        CheckoutHarness harness = new();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(paymentId, DeliveryId)),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.PaymentMethodRequired, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
    }

    [Fact]
    public async Task Confirm_rejects_missing_delivery_without_calling_ordering()
    {
        CheckoutHarness harness = new();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, delivery: null)),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.DeliveryMethodRequired, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
        Assert.Equal(0, harness.Work.Saves);
    }

    [Fact]
    public async Task Confirm_consumes_the_preview_once_when_ordering_succeeds()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        int saves = harness.Work.Saves;

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1")),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, harness.Ordering.ConfirmCalls);
        Assert.Equal(saves + 1, harness.Work.Saves);
        CheckoutPreview stored = await harness.RequirePreviewAsync(token);
        Assert.Equal(harness.Now, stored.ConsumedAtUtc);
        using var sent = JsonDocument.Parse(harness.Ordering.LastConfirmBody!);
        Assert.Equal(PaymentId, sent.RootElement.GetProperty("paymentMethodId").GetString());
        Assert.Equal(DeliveryId, sent.RootElement.GetProperty("deliveryMethodId").GetString());
        Assert.Equal("rv1", sent.RootElement.GetProperty("cartRowVersion").GetString());
        Assert.Equal("client-key-1", sent.RootElement.GetProperty("idempotencyKey").GetString());
    }

    [Fact]
    public async Task Confirm_derives_a_stable_idempotency_key_when_the_client_omits_it()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        using var sent = JsonDocument.Parse(harness.Ordering.LastConfirmBody!);
        Assert.Equal($"assistant-checkout-{token}", sent.RootElement.GetProperty("idempotencyKey").GetString());
        Assert.Equal(PaymentId, sent.RootElement.GetProperty("paymentMethodId").GetString());
        Assert.Equal(DeliveryId, sent.RootElement.GetProperty("deliveryMethodId").GetString());
        Assert.Equal("rv1", sent.RootElement.GetProperty("cartRowVersion").GetString());
    }

    [Fact]
    public async Task Confirm_does_not_consume_the_preview_when_ordering_fails()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        int saves = harness.Work.Saves;
        harness.Ordering.ConfirmResult = Result.Failure<string>(
            Error.Problem("Ordering.CheckoutIncomplete", "Payment and delivery methods are required."));

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1")),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.CheckoutIncomplete", result.Error.Code);
        Assert.Equal(1, harness.Ordering.ConfirmCalls);
        Assert.Equal(saves, harness.Work.Saves);
        CheckoutPreview stored = await harness.RequirePreviewAsync(token);
        Assert.Null(stored.ConsumedAtUtc);
    }

    [Fact]
    public async Task Confirm_rejects_a_fingerprint_mismatch_without_consuming_or_ordering()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        int saves = harness.Work.Saves;

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, OtherDeliveryId, token, "client-key-1")),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.PreviewInvalid, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
        Assert.Equal(saves, harness.Work.Saves);
        CheckoutPreview stored = await harness.RequirePreviewAsync(token);
        Assert.Null(stored.ConsumedAtUtc);
    }

    [Fact]
    public async Task Confirm_replays_ordering_when_preview_was_already_consumed()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        string body = Body(PaymentId, DeliveryId, token, "client-key-1");

        Result<string> first = await harness.Handler.Handle(harness.Confirm(body), CancellationToken.None);
        Assert.True(first.IsSuccess);
        int saves = harness.Work.Saves;
        CheckoutPreview stored = await harness.RequirePreviewAsync(token);
        Assert.Equal(harness.Now, stored.ConsumedAtUtc);

        Result<string> second = await harness.Handler.Handle(harness.Confirm(body), CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(2, harness.Ordering.ConfirmCalls);
        Assert.Equal(saves, harness.Work.Saves);
        Assert.Equal(harness.Now, stored.ConsumedAtUtc);
        using var sent = JsonDocument.Parse(harness.Ordering.LastConfirmBody!);
        Assert.Equal("client-key-1", sent.RootElement.GetProperty("idempotencyKey").GetString());
    }

    [Fact]
    public async Task Confirm_rejects_consumed_preview_when_fingerprint_differs()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        string body = Body(PaymentId, DeliveryId, token, "client-key-1");

        Assert.True((await harness.Handler.Handle(harness.Confirm(body), CancellationToken.None)).IsSuccess);
        int confirmCalls = harness.Ordering.ConfirmCalls;

        Result<string> mismatched = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, OtherDeliveryId, token, "client-key-1")),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.PreviewInvalid, mismatched.Error);
        Assert.Equal(confirmCalls, harness.Ordering.ConfirmCalls);
    }

    [Fact]
    public async Task Preview_methods_only_returns_no_confirm_token()
    {
        CheckoutHarness harness = new();
        harness.Ordering.PreviewResult = Result.Success(
            """{"payableMinorUnits":0,"cartRowVersion":"rv1","quoteCalculated":false,"paymentMethods":[{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","name":"Cash"}],"deliveryMethods":[{"id":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","name":"Courier"}]}""");

        Result<string> preview = await harness.Handler.Handle(
            new CheckoutProxyCommand(
                harness.CartId,
                harness.UserId,
                "bearer",
                Body(payment: null, delivery: null, previewToken: null, idempotencyKey: null, cartRowVersion: null, methodsOnly: true),
                false),
            CancellationToken.None);

        Assert.True(preview.IsSuccess);
        using var json = JsonDocument.Parse(preview.Value);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("previewToken").ValueKind);
        Assert.Equal(0, harness.Work.Saves);
    }

    [Fact]
    public async Task Confirm_rejects_missing_vendor_branch_without_calling_ordering()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1", vendorBranchId: null)),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.VendorBranchRequired, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
    }

    [Fact]
    public async Task Preview_with_multiple_branches_and_no_branch_does_not_issue_a_confirm_token()
    {
        CheckoutHarness harness = new();
        harness.Ordering.PreviewResult = Result.Success(
            """{"cartId":"11111111-1111-1111-1111-111111111111","payableMinorUnits":3000,"subtotalMinorUnits":3000,"discountMinorUnits":0,"taxMinorUnits":0,"cartRowVersion":"rv1","quoteCalculated":true,"paymentMethods":[],"deliveryMethods":[],"appliedDiscounts":[],"volumeGifts":[],"vendorGroups":[{"vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff","totalMinorUnits":1000},{"vendorBranchId":"99999999-9999-9999-9999-999999999999","totalMinorUnits":2000}]}""");

        Result<string> preview = await harness.Handler.Handle(
            new CheckoutProxyCommand(
                harness.CartId,
                harness.UserId,
                "bearer",
                Body(PaymentId, DeliveryId, cartRowVersion: null, vendorBranchId: null),
                false),
            CancellationToken.None);

        Assert.True(preview.IsSuccess);
        using var json = JsonDocument.Parse(preview.Value);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("previewToken").ValueKind);
        Assert.Equal(0, harness.Work.Saves);
    }

    [Fact]
    public async Task Preview_strips_stock_counts_and_keeps_gift_quantities()
    {
        CheckoutHarness harness = new();
        harness.Ordering.PreviewResult = Result.Success(
            """{"cartId":"11111111-1111-1111-1111-111111111111","payableMinorUnits":1500,"subtotalMinorUnits":1500,"discountMinorUnits":0,"taxMinorUnits":0,"cartRowVersion":"rv1","quoteCalculated":true,"availableQuantity":42,"paymentMethods":[],"deliveryMethods":[],"appliedDiscounts":[],"vendorGroups":[{"vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff","totalMinorUnits":1500}],"volumeGifts":[{"discountId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","name":"طرح","status":"RequireSelection","vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff","options":[{"optionId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","availability":"Unavailable","availableQuantity":9,"items":[{"productId":"cccccccc-cccc-cccc-cccc-cccccccccccc","name":"روغن","quantity":2,"unit":"عدد"}]}]}]}""");

        Result<string> preview = await harness.Handler.Handle(
            new CheckoutProxyCommand(
                harness.CartId,
                harness.UserId,
                "bearer",
                Body(PaymentId, DeliveryId, cartRowVersion: null),
                false),
            CancellationToken.None);

        Assert.True(preview.IsSuccess);
        Assert.DoesNotContain("availableQuantity", preview.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"quantity\":2", preview.Value, StringComparison.Ordinal);
        Assert.Contains("Unavailable", preview.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirm_returns_ordering_volume_gift_rejection_without_consuming_the_token()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();
        int saves = harness.Work.Saves;
        harness.Ordering.ConfirmResult = Result.Failure<string>(
            Error.Problem("Ordering.VolumeGiftSelectionRequired", "Volume gift selection is required."));

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1")),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.VolumeGiftSelectionRequired", result.Error.Code);
        Assert.Equal(1, harness.Ordering.ConfirmCalls);
        Assert.Equal(saves, harness.Work.Saves);
        CheckoutPreview stored = await harness.RequirePreviewAsync(token);
        Assert.Null(stored.ConsumedAtUtc);
    }

    [Fact]
    public async Task Confirm_accepts_authoritative_response_cart_row_version()
    {
        CheckoutHarness harness = new();
        harness.Ordering.PreviewResult = Result.Success(
            """{"cartId":"11111111-1111-1111-1111-111111111111","payableMinorUnits":1500,"subtotalMinorUnits":1500,"discountMinorUnits":0,"taxMinorUnits":0,"cartRowVersion":"rv-server","quoteCalculated":true,"paymentMethods":[],"deliveryMethods":[],"appliedDiscounts":[],"volumeGifts":[]}""");

        Result<string> preview = await harness.Handler.Handle(
            new CheckoutProxyCommand(
                harness.CartId,
                harness.UserId,
                "bearer",
                Body(PaymentId, DeliveryId, cartRowVersion: null),
                false),
            CancellationToken.None);
        Assert.True(preview.IsSuccess);
        using var previewJson = JsonDocument.Parse(preview.Value);
        string token = previewJson.RootElement.GetProperty("previewToken").GetString()
            ?? throw new InvalidOperationException("Preview token was missing.");

        Result<string> confirmed = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1", cartRowVersion: "rv-server")),
            CancellationToken.None);

        Assert.True(confirmed.IsSuccess);
        Assert.Equal(1, harness.Ordering.ConfirmCalls);
        using var sent = JsonDocument.Parse(harness.Ordering.LastConfirmBody!);
        Assert.Equal("rv-server", sent.RootElement.GetProperty("cartRowVersion").GetString());
    }

    [Fact]
    public async Task Confirm_rejects_when_confirm_cart_row_version_differs_from_preview()
    {
        CheckoutHarness harness = new();
        string token = await harness.IssuePreviewAsync();

        Result<string> result = await harness.Handler.Handle(
            harness.Confirm(Body(PaymentId, DeliveryId, token, "client-key-1", cartRowVersion: "rv-changed")),
            CancellationToken.None);

        Assert.Equal(AssistantErrors.PreviewInvalid, result.Error);
        Assert.Equal(0, harness.Ordering.ConfirmCalls);
    }

    private static string Body(
        string? payment,
        string? delivery,
        string? previewToken = null,
        string? idempotencyKey = null,
        string? cartRowVersion = "rv1",
        bool methodsOnly = false,
        string? vendorBranchId = BranchId)
    {
        List<string> parts =
        [
            $"\"customerId\":\"{CustomerIdText}\"",
            $"\"storeId\":\"{StoreIdText}\""
        ];
        if (cartRowVersion is not null)
        {
            parts.Add($"\"cartRowVersion\":\"{cartRowVersion}\"");
        }

        if (methodsOnly)
        {
            parts.Add("\"methodsOnly\":true");
        }

        if (payment is not null)
        {
            parts.Add($"\"paymentMethodId\":\"{payment}\"");
        }

        if (delivery is not null)
        {
            parts.Add($"\"deliveryMethodId\":\"{delivery}\"");
        }

        if (!string.IsNullOrEmpty(vendorBranchId))
        {
            parts.Add($"\"vendorBranchId\":\"{vendorBranchId}\"");
        }

        if (previewToken is not null)
        {
            parts.Add($"\"previewToken\":\"{previewToken}\"");
        }

        if (idempotencyKey is not null)
        {
            parts.Add($"\"idempotencyKey\":\"{idempotencyKey}\"");
        }

        return "{" + string.Join(',', parts) + "}";
    }

    private sealed class CheckoutHarness
    {
        public CheckoutHarness()
        {
            Ordering = new RecordingOrderingApi();
            Store = new PreviewStore();
            Work = new CountingUnitOfWork();
            Now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
            CartId = Guid.Parse("11111111-1111-1111-1111-111111111111");
            UserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
            Handler = new CheckoutProxyCommandHandler(Ordering, Store, Work, new FixedClock(Now));
        }

        public RecordingOrderingApi Ordering { get; }

        public PreviewStore Store { get; }

        public CountingUnitOfWork Work { get; }

        public DateTime Now { get; }

        public Guid CartId { get; }

        public Guid UserId { get; }

        public CheckoutProxyCommandHandler Handler { get; }

        public CheckoutProxyCommand Confirm(string body) =>
            new(CartId, UserId, "bearer", body, true);

        public async Task<string> IssuePreviewAsync()
        {
            Result<string> preview = await Handler.Handle(
                new CheckoutProxyCommand(CartId, UserId, "bearer", Body(PaymentId, DeliveryId), false),
                CancellationToken.None);
            Assert.True(preview.IsSuccess);
            using var json = JsonDocument.Parse(preview.Value);
            return json.RootElement.GetProperty("previewToken").GetString()
                ?? throw new InvalidOperationException("Preview token was missing.");
        }

        public async Task<CheckoutPreview> RequirePreviewAsync(string token) =>
            await Store.GetCheckoutPreviewByTokenAsync(token, CancellationToken.None)
            ?? throw new InvalidOperationException("Preview was not stored.");
    }

    private sealed class RecordingOrderingApi : IOrderingCartApi
    {
        public Result<string> PreviewResult { get; set; } = Result.Success(
            """{"cartId":"11111111-1111-1111-1111-111111111111","payableMinorUnits":1500,"subtotalMinorUnits":1500,"discountMinorUnits":0,"taxMinorUnits":0,"cartRowVersion":"rv1","quoteCalculated":true,"paymentMethods":[],"deliveryMethods":[],"appliedDiscounts":[],"volumeGifts":[]}""");

        public Result<string> ConfirmResult { get; set; } = Result.Success(
            """{"orderId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee","status":"Submitted","discountCommitPending":false}""");

        public int ConfirmCalls { get; private set; }

        public string? LastConfirmBody { get; private set; }

        public Task<Result<string>> ListCartsAsync(
            Guid actorUserId,
            Guid storeId,
            string bearerToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("""{"items":[]}"""));

        public Task<Result<string>> AddProductsAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<OrderingCartProductLine> lines,
            string idempotencyKey,
            string bearerToken,
            bool allowPartialStockFailures = false,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> RemoveCartItemAsync(
            Guid actorUserId,
            Guid cartId,
            Guid itemId,
            string idempotencyKey,
            string bearerToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> GetRecentOrdersAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            int limit,
            string bearerToken,
            string? search = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("""{"items":[]}"""));

        public Task<Result<string>> PreviewCheckoutAsync(
            Guid actorUserId,
            Guid cartId,
            string bearerToken,
            string bodyJson,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(PreviewResult);

        public Task<Result<string>> GetOrderAsync(
            Guid actorUserId,
            Guid orderId,
            Guid customerId,
            Guid storeId,
            string bearerToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> ReorderAsync(
            Guid actorUserId,
            Guid orderId,
            Guid storeId,
            string idempotencyKey,
            string bearerToken,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(
            Guid actorUserId,
            Guid cartId,
            string bearerToken,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            Guid? vendorBranchId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> ConfirmCheckoutAsync(
            Guid actorUserId,
            Guid orderUserId,
            Guid cartId,
            string bearerToken,
            string bodyJson,
            Guid? visitId = null,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            ConfirmCalls++;
            LastConfirmBody = bodyJson;
            return Task.FromResult(ConfirmResult);
        }
    }

    private sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(1);
        }
    }

    private sealed class FixedClock(DateTime utc) : IDateTimeProvider
    {
        public DateTime UtcNow => utc;

        public DateTime Now => utc;
    }

    private sealed class PreviewStore : IAssistantRepository
    {
        private readonly Dictionary<string, CheckoutPreview> _previews = new(StringComparer.Ordinal);

        public void AddCheckoutPreview(CheckoutPreview preview) => _previews[preview.Token] = preview;

        public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(_previews.TryGetValue(token, out CheckoutPreview? preview) ? preview : null);

        public void AddConversation(Conversation conversation) => throw new NotSupportedException();

        public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Conversation?> GetOpenConversationAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void AddMessage(ConversationMessage message) => throw new NotSupportedException();

        public void AddTurn(AgentTurn turn) => throw new NotSupportedException();

        public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<AgentTurn?> GetTurnByRequestIdAsync(
            Guid conversationId,
            string requestId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void AddMemory(CustomerMemory memory) => throw new NotSupportedException();

        public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(
            Guid customerId,
            Guid storeId,
            DateTime now,
            int limit,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
            Guid customerId,
            Guid storeId,
            DateTime now,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void RemoveMemory(CustomerMemory memory) => throw new NotSupportedException();

        public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
            int page,
            int pageSize,
            Guid? userId,
            Guid? customerId,
            Guid? storeId,
            ConversationStatus? status,
            string? searchTerm,
            IReadOnlyCollection<Guid> matchedCustomerIds,
            IReadOnlyCollection<Guid> matchedUserIds,
            IReadOnlyCollection<Guid> matchedStoreIds,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
            int page,
            int pageSize,
            Guid? customerId,
            Guid? storeId,
            MemoryStatus? status,
            string? searchTerm,
            IReadOnlyCollection<Guid> matchedCustomerIds,
            IReadOnlyCollection<Guid> matchedStoreIds,
            IReadOnlyCollection<Guid> matchedUserIds,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
            int page,
            int pageSize,
            Guid? conversationId,
            TurnStatus? status,
            string? searchTerm,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
            int page,
            int pageSize,
            Guid? conversationId,
            MessageRole? role,
            string? toolName,
            string? searchTerm,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
            Guid conversationId,
            int limit,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(
            DateTime olderThanUtc,
            int limit,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(
            DateTime olderThanUtc,
            int limit,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
