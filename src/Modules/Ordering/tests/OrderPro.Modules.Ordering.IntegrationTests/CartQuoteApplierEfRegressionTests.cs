using OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;
using OrderPro.Modules.Ordering.Infrastructure.Deliveries.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;
using OrderPro.Modules.Ordering.Application.Carts.Commands.ChooseCartVolumeGift;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Routing;
using OrderPro.Modules.Ordering.Infrastructure.VendorOrders;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class CartQuoteApplierEfRegressionTests
{
    private const string TargetBarcode = "6260010519860";
    private const long TargetUnitPrice = 7_926_700;
    private static readonly DateTime At = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorBranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid TargetProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherProductId = Guid.Parse("20000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Volume_gift_preview_choice_checkout_and_order_read_use_same_purchase()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var db = new SqlConnectionStringBuilder(server) { InitialCatalog = $"OrderPro_VolumeGift_{Guid.NewGuid():N}" };
        DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
            .UseSqlServer(db.ConnectionString).Options;
        await using var context = new OrderingDbContext(options);
        try
        {
            await context.Database.MigrateAsync("20261208165619_AddVolumeGiftChoices", ct);
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO [ordering].[CartVolumeGiftChoices]
                  ([Id],[CartId],[VendorBranchId],[DiscountId],[TierId],[Waived],[ChosenAtUtc])
                VALUES (NEWID(),NEWID(),NEWID(),NEWID(),NEWID(),1,SYSUTCDATETIME());
                """, ct);
            await context.Database.MigrateAsync(ct);
            Assert.Null((await context.Set<CartVolumeGiftChoice>().SingleAsync(ct)).PurchaseFingerprint);

            (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context);
            Assert.True(CartQuoteApplier.Apply(repository, cart, null, Quote(TargetProductId, TargetUnitPrice),
                Facts(TargetProductId, TargetBarcode) with { PiecesPerCarton = 12 }, 120).IsSuccess);
            PaymentMethod payment = PaymentMethod.Create("cash", "Cash", "", 0, true, true, false, false, At).Value;
            DeliveryMethod delivery = DeliveryMethod.Create("courier", "Courier", "", 0, true, true, At).Value;
            context.AddRange(payment, delivery);
            await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            var reward = new EngagementVolumeReward(Guid.NewGuid(), VendorId, Guid.NewGuid(), "Carton", "GiftChoice",
                null, null,
                [
                    new EngagementVolumeGiftOption(Guid.NewGuid(),
                        [new EngagementVolumeGiftItem(TargetProductId, 1, "Piece"), new EngagementVolumeGiftItem(OtherProductId, 2, "Piece")]),
                    new EngagementVolumeGiftOption(Guid.NewGuid(), [new EngagementVolumeGiftItem(OtherProductId, 5, "Piece")])
                ], "Gift tier", 10m);
            var engagement = new FourPercentThresholdEngagement { GiftReward = reward };
            var customer = new CustomerClient();
            var catalog = new FactsClient(useCartons: true);
            var pricing = new CheckoutPricingClient();
            var stock = new GiftStock();
            var clock = new PreviewClock();
            var payments = new PreviewPaymentMethods(payment);
            var deliveries = new PreviewDeliveryMethods(delivery);
            var previewHandler = new PreviewCheckoutCommandHandler(
                repository, payments, deliveries, customer, catalog, pricing, engagement, clock, stock);
            var previewCommand = new PreviewCheckoutCommand(UserId, "token", cart.Id, VendorId, VendorBranchId, payment.Id, delivery.Id);
            Result<CheckoutPreviewResponse> initial = await previewHandler.Handle(previewCommand, ct);
            Assert.True(initial.IsSuccess, initial.Error.ToString());
            CheckoutPreviewVolumeGiftResponse gift = Assert.Single(initial.Value.VolumeGifts);
            Assert.Equal("RequireSelection", gift.Status);
            Assert.Equal(0, initial.Value.DiscountMinorUnits);
            Assert.Equal(2, gift.Options[0].Items.Count);
            Assert.All(gift.Options[0].Items, line => Assert.NotEmpty(line.Name));

            var chooseHandler = new ChooseCartVolumeGiftCommandHandler(repository, customer, catalog, pricing, stock,
                engagement, new OrderingUnitOfWork(context), clock);
            stock.UnknownProductId = TargetProductId;
            Result<CheckoutPreviewResponse> partial = await previewHandler.Handle(previewCommand, ct);
            Assert.Equal(["InventoryError", "Available"],
                Assert.Single(partial.Value.VolumeGifts).Options.Select(option => option.Availability).ToArray());
            stock.UnknownProductId = null;
            stock.UnavailableProductId = OtherProductId;
            Result<CheckoutPreviewResponse> unavailable = await previewHandler.Handle(previewCommand, ct);
            Assert.Equal("RequireWaiver", Assert.Single(unavailable.Value.VolumeGifts).Status);
            var waive = new ChooseCartVolumeGiftCommand(UserId, "token", cart.Id, VendorBranchId, reward.DiscountId,
                null, true, unavailable.Value.CartRowVersion, payment.Id, reward.TierId);
            Assert.True((await chooseHandler.Handle(waive, ct)).IsSuccess);
            Result<CheckoutPreviewResponse> waived = await previewHandler.Handle(previewCommand, ct);
            Assert.Equal("ConfirmWaiver", Assert.Single(waived.Value.VolumeGifts).Status);
            Cart loadedCart = (await repository.GetOwnedAsync(UserId, cart.Id, ct))!;
            CartItem adjusted = Assert.Single(loadedCart.Items);
            Assert.True(adjusted.ReplaceQuote(132, adjusted.PriceId, adjusted.UnitPriceMinorUnits, adjusted.Currency,
                adjusted.PricedAtUtc, adjusted.PriceValidFromUtc, adjusted.PriceValidUntilUtc).IsSuccess);
            loadedCart.Touch(loadedCart.UpdatedAtUtc.AddSeconds(1));
            await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
            Result<CheckoutPreviewResponse> changed = await previewHandler.Handle(previewCommand, ct);
            Assert.Equal("RequireWaiver", Assert.Single(changed.Value.VolumeGifts).Status);
            Assert.True((await chooseHandler.Handle(waive, ct)).IsFailure);

            stock.UnavailableProductId = null;
            Result<CheckoutPreviewResponse> restored = await previewHandler.Handle(previewCommand, ct);
            var decision = new ChooseCartVolumeGiftCommand(UserId, "token", cart.Id, VendorBranchId, reward.DiscountId,
                gift.Options[0].OptionId, false, restored.Value.CartRowVersion, payment.Id, reward.TierId);
            Result chosen = await chooseHandler.Handle(decision, ct);
            Assert.True(chosen.IsSuccess, chosen.Error.ToString());
            context.ChangeTracker.Clear();
            Assert.True((await chooseHandler.Handle(decision, ct)).IsFailure);

            Result<CheckoutPreviewResponse> updated = await previewHandler.Handle(previewCommand, ct);
            Assert.True(updated.IsSuccess, updated.Error.ToString());
            Assert.NotEqual(restored.Value.CartRowVersion, updated.Value.CartRowVersion);
            Assert.Equal("ConfirmGift", Assert.Single(updated.Value.VolumeGifts).Status);

            var checkoutHandler = new CheckoutCartCommandHandler(repository, new OrderCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)),
                new VendorOrderCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)), OrderingPersistenceFixture.Idempotency(context),
                payments, deliveries, customer, customer, catalog, pricing, stock, engagement, new OrderingUnitOfWork(context),
                clock, NullLogger<CheckoutCartCommandHandler>.Instance, new DisabledStockReservationCoordinator());
            var checkout = new CheckoutCartCommand(UserId, UserId, null, "token", cart.Id, payment.Id,
                delivery.Id, VendorId, VendorBranchId, null, updated.Value.CartRowVersion, "gift-checkout-integration");
            context.ChangeTracker.Clear();
            Result<CheckoutResponse> submitted = await checkoutHandler.Handle(checkout, ct);
            Assert.True(submitted.IsSuccess, submitted.Error.ToString());
            Result<CheckoutResponse> replay = await checkoutHandler.Handle(checkout, ct);
            Assert.True(replay.IsSuccess, replay.Error.ToString());
            Assert.Equal(submitted.Value.OrderId, replay.Value.OrderId);
            Assert.Equal(1, engagement.ReserveCalls);

            var orderReader = new GetOrderQueryHandler(
                new OrdersQueryRepository(OrderingPersistenceFixture.QueryExecutor(new DbConnectionFactory(db.ConnectionString))),
                new GiftIdentity(),
                customer);
            Result<OrderResponse> read = await orderReader.Handle(
                new GetOrderQuery(UserId, UserId, submitted.Value.OrderId, CustomerId, StoreId, true, "token"), ct);
            Assert.True(read.IsSuccess, read.Error.ToString());
            OrderLineResponse[] gifts = [.. read.Value.Lines.Where(line => line.IsVolumeGift)];
            Assert.Equal(2, gifts.Length);
            Assert.All(gifts, line =>
            {
                Assert.Equal(0, line.TotalMinorUnits);
                Assert.Contains(gift.Options[0].OptionId.ToString("N"), line.GiftReference);
            });
            Assert.Contains(gifts, line => line.ProductId == TargetProductId && line.Quantity == 1);
            Assert.Contains(gifts, line => line.ProductId == OtherProductId && line.Quantity == 2);
            Assert.Equal(updated.Value.PayableMinorUnits, read.Value.TotalMinorUnits);
            var driverId = Guid.NewGuid();
            context.Add(DeliveryAssignment.Assign(submitted.Value.OrderId, driverId, At).Value);
            await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
            var deliveriesReader = new GetDriverDeliveriesQueryHandler(new DeliveriesQueryRepository(OrderingPersistenceFixture.QueryExecutor(new DbConnectionFactory(db.ConnectionString))));
            Result<IReadOnlyList<DeliveryAssignmentResponse>> delivered = await deliveriesReader.Handle(
                new GetDriverDeliveriesQuery(driverId), ct);
            Assert.True(delivered.IsSuccess, delivered.Error.ToString());
            Assert.Equal(gifts.Select(line => line.Id).Order(),
                Assert.Single(delivered.Value).GiftItems.Select(line => line.OrderLineId).Order());
        }
        finally
        {
            await context.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Methods_only_preview_does_not_calculate_discount_quote()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);
        Result<CartItem> added = CartQuoteApplier.Apply(
            repository, cart, existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode), quantity: 1);
        Assert.True(added.IsSuccess);

        PaymentMethod payment = PaymentMethod.Create("cash", "Cash", "", 0, true, true, false, false, At).Value;
        DeliveryMethod delivery = DeliveryMethod.Create("courier", "Courier", "", 0, true, true, At).Value;
        var engagement = new FourPercentThresholdEngagement();
        var handler = new PreviewCheckoutCommandHandler(
            new PreviewCartRepository(cart),
            new PreviewPaymentMethods(payment),
            new PreviewDeliveryMethods(delivery),
            new CustomerClient(),
            new FactsClient(),
            new CheckoutPricingClient(),
            engagement,
            new PreviewClock());

        Result<CheckoutPreviewResponse> methods = await handler.Handle(
            new PreviewCheckoutCommand(UserId, "token", cart.Id, VendorId, VendorBranchId, null, null, true),
            CancellationToken.None);
        Assert.True(methods.IsSuccess);
        Assert.False(methods.Value.QuoteCalculated);
        Assert.Equal(payment.Id, Assert.Single(methods.Value.PaymentMethods).Id);
        Assert.Equal(delivery.Id, Assert.Single(methods.Value.DeliveryMethods).Id);
        Assert.Equal(0, engagement.QuoteCalls);

        Result<CheckoutPreviewResponse> priced = await handler.Handle(
            new PreviewCheckoutCommand(UserId, "token", cart.Id, VendorId, VendorBranchId, payment.Id, delivery.Id),
            CancellationToken.None);
        Assert.True(priced.IsSuccess);
        Assert.True(priced.Value.QuoteCalculated);
        Assert.Equal(1, engagement.QuoteCalls);
    }

    [Fact]
    public async Task Checkout_preflight_reads_distinct_catalog_facts_in_one_request()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);
        Result<CartItem> added = CartQuoteApplier.Apply(
            repository, cart, existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode), quantity: 1);
        Assert.True(added.IsSuccess);

        var catalog = new FactsClient();
        var pricing = new CheckoutPricingClient();
        Result<CheckoutContext> result = await CheckoutWorkflow.PrepareAsync(
            cart, cart.Items.ToArray(), new CustomerClient(), UserId, catalog,
            pricing, "token", At, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, catalog.BulkCalls);
        Assert.Equal(0, catalog.SingleCalls);
        Assert.Equal(2, result.Value.Facts.Count);
        Assert.Equal(1, pricing.BatchCalls);
        Assert.Equal(2, pricing.LastBatchSize);
    }

    [Fact]
    public void New_item_is_present_once_in_tracked_cart_and_once_as_added_entity()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);

        Assert.True(applied.IsSuccess);
        Guid itemId = applied.Value.Id;
        Assert.Single(cart.Items, item => item.Id == itemId);

        EntityEntry<CartItem> entry = Assert.Single(
            context.ChangeTracker.Entries<CartItem>(),
            tracked => tracked.Entity.Id == itemId);
        Assert.Equal(EntityState.Added, entry.State);
    }

    [Fact]
    public async Task Immediate_add_response_matches_persisted_shape_before_discount_threshold()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);

        Result<CartItem> applied = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);

        Assert.True(applied.IsSuccess);
        CartResponse immediate = await PriceAsync(cart, cart.Items.ToArray());
        Assert.True(immediate.PricingComplete);
        CartItem[] persistedShape = context.ChangeTracker.Entries<CartItem>()
            .Select(entry => entry.Entity)
            .OrderBy(item => item.Id)
            .ToArray();
        CartResponse reloaded = await PriceAsync(cart, persistedShape);

        CartItemResponse[] immediateItems =
            [.. immediate.VendorBranches.SelectMany(branch => branch.Items)];
        Assert.Equal(immediateItems.Length, immediateItems.Select(item => item.Id).Distinct().Count());
        CartItemResponse target = Assert.Single(
            immediateItems,
            item => item.Id == applied.Value.Id);
        CartItemResponse reloadedTarget = Assert.Single(
            reloaded.VendorBranches.SelectMany(branch => branch.Items),
            item => item.Id == applied.Value.Id);
        Assert.Equal(1, target.Quantity);
        Assert.Equal(0m, target.Price.CurrentMarginPercent);
        Assert.Equal(4m, target.Price.MaxMarginPercent);
        Assert.Empty(target.AppliedDiscounts ?? []);
        Assert.NotEqual(8m, target.Price.CurrentMarginPercent);

        Assert.Equal(3, immediate.VendorBranches.SelectMany(branch => branch.Items).Sum(item => item.Quantity));
        Assert.Equal(reloaded.TotalMinorUnits, immediate.TotalMinorUnits);
        Assert.Equal(reloaded.DiscountMinorUnits, immediate.DiscountMinorUnits);
        Assert.Equal(reloadedTarget.Quantity, target.Quantity);
        Assert.Equal(reloadedTarget.Price.FinalPrice, target.Price.FinalPrice);
        Assert.Equal(reloadedTarget.Price.CurrentMarginPercent, target.Price.CurrentMarginPercent);
        Assert.Equal(reloadedTarget.AppliedDiscounts, target.AppliedDiscounts);
        Assert.Equal(reloaded.VendorBranches.SelectMany(branch => branch.Items).Count(), immediateItems.Length);
    }

    [Fact]
    public async Task Display_response_without_audience_token_is_marked_incomplete()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, _) = CreateTrackedCart(context, includeOtherProduct: true);
        CartResponse snapshot = CartResponseFactory.Create(cart, cart.Items.ToArray(), replayed: false);

        CartResponse response = await CartDisplayPriceApplier.ApplyCartAsync(
            snapshot,
            new FactsClient(),
            new CustomerClient(),
            new FourPercentThresholdEngagement(),
            UserId,
            string.Empty,
            CancellationToken.None);

        Assert.False(response.PricingComplete);
    }

    [Fact]
    public async Task Increasing_target_quantity_to_two_applies_four_percent_once()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context, includeOtherProduct: true);
        Result<CartItem> first = CartQuoteApplier.Apply(
            repository,
            cart,
            existing: null,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 1);
        Assert.True(first.IsSuccess);

        Result<CartItem> updated = CartQuoteApplier.Apply(
            repository,
            cart,
            first.Value,
            Quote(TargetProductId, TargetUnitPrice),
            Facts(TargetProductId, TargetBarcode),
            quantity: 2);
        Assert.True(updated.IsSuccess);

        CartResponse response = await PriceAsync(cart, cart.Items.ToArray());
        CartItemResponse target = Assert.Single(
            response.VendorBranches.SelectMany(branch => branch.Items),
            item => item.Id == first.Value.Id);

        Assert.Equal(4, response.VendorBranches.SelectMany(branch => branch.Items).Sum(item => item.Quantity));
        Assert.Equal(2, target.Quantity);
        Assert.Equal(4m, target.Price.CurrentMarginPercent);
        Assert.Equal(4m, target.Price.MaxMarginPercent);
        CartLineAppliedDiscountResponse discount = Assert.Single(target.AppliedDiscounts ?? []);
        Assert.Equal(4m, discount.Percent);
        Assert.Equal(634_136, discount.AmountMinorUnits);
    }

    [Fact]
    public async Task Cart_and_checkout_forward_the_same_carton_share_lines_to_engagement()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        (Cart cart, CartCommandRepository repository) = CreateTrackedCart(context);
        CatalogDiscountFacts firstFacts = Facts(TargetProductId, TargetBarcode) with { PiecesPerCarton = 12 };
        CatalogDiscountFacts secondFacts = Facts(OtherProductId, "OTHER") with { PiecesPerCarton = 15 };
        Assert.True(CartQuoteApplier.Apply(
            repository, cart, null, Quote(TargetProductId, TargetUnitPrice), firstFacts, 4).IsSuccess);
        Assert.True(CartQuoteApplier.Apply(
            repository, cart, null, Quote(OtherProductId, 1_000_000), secondFacts, 10).IsSuccess);
        CartItem[] items = [.. cart.Items];
        var catalog = new FactsClient(useCartons: true);
        var customer = new CustomerClient();
        var pricing = new CheckoutPricingClient();
        var engagement = new FourPercentThresholdEngagement();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        CartResponse displayed = await CartDisplayPriceApplier.ApplyCartAsync(
            CartResponseFactory.Create(cart, items, replayed: false),
            catalog, customer, engagement, UserId, "token", cancellationToken);
        DiscountQuoteLine[] displayLines = [.. engagement.LastQuoteLines.OrderBy(line => line.ItemId)];

        PaymentMethod payment = PaymentMethod.Create("cash", "Cash", "", 0, true, true, false, false, At).Value;
        DeliveryMethod delivery = DeliveryMethod.Create("courier", "Courier", "", 0, true, true, At).Value;
        var previewHandler = new PreviewCheckoutCommandHandler(
            new PreviewCartRepository(cart), new PreviewPaymentMethods(payment), new PreviewDeliveryMethods(delivery),
            customer, catalog, pricing, engagement, new PreviewClock());
        Result<CheckoutPreviewResponse> preview = await previewHandler.Handle(
            new PreviewCheckoutCommand(UserId, "token", cart.Id, VendorId, VendorBranchId, payment.Id, delivery.Id),
            cancellationToken);

        // Order submission uses QuoteLines from the same preflight as checkout preview.
        Result<CheckoutContext> submission = await CheckoutWorkflow.PrepareAsync(
            cart, items, customer, UserId, catalog, pricing, "token", At, cancellationToken);

        Assert.True(displayed.PricingComplete);
        Assert.True(preview.IsSuccess);
        Assert.True(submission.IsSuccess);
        Assert.Contains(displayLines, line => line.ProductId == TargetProductId && line is { Quantity: 4, PiecesPerCarton: 12 });
        Assert.Contains(displayLines, line => line.ProductId == OtherProductId && line is { Quantity: 10, PiecesPerCarton: 15 });
        Assert.Equal(displayLines, engagement.LastQuoteLines.OrderBy(line => line.ItemId).ToArray());
        Assert.Equal(displayLines, submission.Value.QuoteLines.OrderBy(line => line.ItemId).ToArray());
        Assert.Equal(displayed.DiscountMinorUnits, preview.Value.DiscountMinorUnits);
    }

    private static (Cart Cart, CartCommandRepository Repository) CreateTrackedCart(
        OrderingDbContext context,
        bool includeOtherProduct = false)
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        if (includeOtherProduct)
        {
            CartItem other = CartItem.Create(
                cart.Id,
                OtherProductId,
                Guid.Parse("30000000-0000-0000-0000-000000000002"),
                VendorId,
                VendorBranchId,
                Guid.Parse("40000000-0000-0000-0000-000000000002"),
                quantity: 2,
                price: 1_000_000,
                currency: "IRR",
                pricedAt: At,
                validFrom: At,
                validUntil: null).Value;
            cart.AddItem(other);
        }

        context.Set<Cart>().Add(cart);
        return (cart, new CartCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)));
    }

    private static async Task<CartResponse> PriceAsync(Cart cart, IReadOnlyList<CartItem> items)
    {
        CartResponse response = CartResponseFactory.Create(cart, items, replayed: false);
        return await CartDisplayPriceApplier.ApplyCartAsync(
            response,
            new FactsClient(),
            new CustomerClient(),
            new FourPercentThresholdEngagement(),
            UserId,
            "token",
            CancellationToken.None);
    }

    private static CatalogDiscountFacts Facts(Guid productId, string sku) =>
        new(productId, sku, sku, "piece", 1, 0, 1, 1, 0m, [], null, null);

    private static VerifiedQuote Quote(Guid productId, long price) =>
        new(
            productId == TargetProductId
                ? Guid.Parse("30000000-0000-0000-0000-000000000001")
                : Guid.Parse("30000000-0000-0000-0000-000000000002"),
            productId,
            VendorId,
            VendorBranchId,
            productId == TargetProductId
                ? Guid.Parse("40000000-0000-0000-0000-000000000001")
                : Guid.Parse("40000000-0000-0000-0000-000000000002"),
            price,
            0m,
            "vendor_price",
            "regression",
            "Vendor",
            "IRR",
            At,
            At,
            null,
            1,
            null,
            null);

    private sealed class FactsClient(bool useCartons = false) : ICatalogQueryApi, ICatalogImportApi, ICatalogRuleClient
    {
        public int BulkCalls { get; private set; }
        public int SingleCalls { get; private set; }

        public Task<IReadOnlyList<CatalogProductDisplayLookup>> LookupProductDisplaysAsync(
            IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductDisplayLookup>>(
                [.. productIds.Select(id => new CatalogProductDisplayLookup(id, "Product", "", "Piece", "Piece"))]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            BulkCalls++;
            IReadOnlyList<CatalogProductDiscountFacts> facts =
            [
                .. productIds.Distinct().Select(id => PublicFacts(
                    id,
                    id == TargetProductId ? TargetBarcode : "OTHER"))
            ];
            return Task.FromResult(Result.Success(facts));
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            SingleCalls++;
            return Task.FromResult(Result.Success(PublicFacts(
                productId,
                productId == TargetProductId ? TargetBarcode : "OTHER")));
        }

        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken)
        {
            BulkCalls++;
            return Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                productIds.Distinct().ToDictionary(
                    id => id,
                    id => ClientFacts(id, id == TargetProductId ? TargetBarcode : "OTHER"))));
        }

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken)
        {
            SingleCalls++;
            return Task.FromResult(Result.Success(ClientFacts(
                productId,
                productId == TargetProductId ? TargetBarcode : "OTHER")));
        }





        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        private CatalogDiscountFacts ClientFacts(Guid productId, string sku) =>
            Facts(productId, sku) with { PiecesPerCarton = PiecesPerCarton(productId) };

        private CatalogProductDiscountFacts PublicFacts(Guid productId, string sku) =>
            new(productId, sku, sku, "piece", 1, 0, 1, PiecesPerCarton(productId), 0m, [], null, null);

        private int PiecesPerCarton(Guid productId)
        {
            if (!useCartons)
            {
                return 1;
            }

            return productId == TargetProductId ? 12 : 15;
        }
    
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CheckoutPricingClient : IPricingQueryApi, IPricingImportApi
    {
        public int BatchCalls { get; private set; }
        public int LastBatchSize { get; private set; }

        public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
            Guid customerId, Guid storeId, IReadOnlyList<PricingProductOfferLine> lines, string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
                [.. lines.Select(line => new PricingResolvedProductOffer(line.ProductId, line.Quantity,
                    MapOffer(Quote(line.ProductId, 1_000)), null))]));

        public Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingVerifiedOfferRequest> items,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            BatchCalls++;
            LastBatchSize = items.Count;
            Guid targetVendorProductId = Quote(TargetProductId, TargetUnitPrice).VendorProductId;
            IReadOnlyList<PricingVerifiedOffer> offers =
            [
                .. items.Select(item => MapOffer(
                    item.VendorProductId == targetVendorProductId
                    ? Quote(TargetProductId, TargetUnitPrice)
                        : Quote(OtherProductId, 1_000_000)))
            ];
            return Task.FromResult(Result.Success(offers));
        }

        public Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>(
            [
                .. vendorBranchIds.Select(id => new PricingVendorBranchLookup(
                    id,
                    "Branch",
                    "BR",
                    VendorId,
                    "Vendor",
                    IsActive: true))
            ]);



        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId = null,
            Guid? customerId = null,
            Guid? storeId = null,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
            Guid vendorId,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
            Guid vendorBranchId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        private static PricingVerifiedOffer MapOffer(VerifiedQuote quote) =>
            new(
                quote.VendorProductId,
                quote.ProductId,
                quote.VendorId,
                quote.VendorBranchId,
                quote.PriceId,
                quote.SellPrice,
                quote.UnitCost,
                quote.PricingSource,
                quote.PricingReference,
                quote.VendorName,
                quote.Currency,
                quote.PricedAtUtc,
                quote.ValidFromUtc,
                quote.ValidUntilUtc,
                quote.OfferMinimumQuantity,
                quote.SupportedPaymentMethodIds,
                quote.SupportedDeliveryMethodIds);
    
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CustomerClient : ICustomerStoreAccessApi, ICustomerCheckoutApi, ICustomerRuleClient
    {
        public bool StoreActive { get; set; } = true;
        public bool StoreStatusAvailable { get; set; } = true;

        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<T>> ICustomerCheckoutApi.WithActiveStoreAsync<T>(
            Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
            CancellationToken cancellationToken)
        {
            if (!StoreStatusAvailable)
            {
                return Task.FromResult(Result.Failure<T>(
                    Error.Conflict("Stores.CheckoutUnavailable", "Store status is unavailable.")));
            }

            return StoreActive
                ? action(cancellationToken)
                : Task.FromResult(Result.Failure<T>(Error.Conflict("Stores.Inactive", "The store is inactive.")));
        }

        Task<Result<CustomerCheckoutSnapshot>> ICustomerCheckoutApi.GetCheckoutSnapshotAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(true, Audience(customerId, storeId)));

        public Task<Result<CustomerDiscountFacts>> GetAsync(
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new CustomerDiscountFacts(
                customerId,
                storeId,
                [],
                [],
                null,
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty)));

        private static CustomerDiscountAudience Audience(Guid customerId, Guid? storeId) =>
            new(
                customerId,
                storeId,
                [],
                [],
                null,
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty);

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FourPercentThresholdEngagement : IEngagementPricingApi, IEngagementReservationApi
    {
        private static readonly Guid DiscountId = Guid.Parse("50000000-0000-0000-0000-000000000001");
        public int QuoteCalls { get; private set; }
        public int ReserveCalls { get; private set; }
        public EngagementVolumeReward? GiftReward { get; init; }
        public IReadOnlyList<DiscountQuoteLine> LastQuoteLines { get; private set; } = [];

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            // Force the display path onto PreviewCartPrices + QuoteCart, matching the
            // previous IEngagementDiscountClient default that left PriceCart unavailable.
            Task.FromResult(new EngagementCartPricingResult(false, [], null));

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    .. lines.Select(line => new EngagementCartPricePreview(
                    line.ProductId,
                    DiscountPercent: 0m,
                        SuggestedQuantity: 0,
                        line.ItemId,
                        LineDiscountAmountMinorUnits: 0,
                        FinalPriceMinorUnits: 0,
                        MaxMarginPercent: 4m,
                        line.Quantity,
                        line.CorrelationId))
                ],
                null));

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            QuoteCalls++;
            LastQuoteLines =
            [
                .. lines.Select(line => new DiscountQuoteLine(
                    line.ItemId,
                    line.ProductId,
                    line.VendorId,
                    line.Quantity,
                    line.UnitPriceMinorUnits,
                    line.PiecesPerCarton,
                    line.CategoryIds,
                    line.VendorBranchId))
            ];
            long subtotal = lines.Sum(line => checked(line.UnitPriceMinorUnits * line.Quantity));
            if (GiftReward is { } reward)
            {
                return Task.FromResult(new EngagementCartPricingResult(true, [],
                    new EngagementCartQuote(subtotal, 0, subtotal, []) { VolumeRewards = [reward] }));
            }

            if (lines.Sum(line => line.Quantity) < 4)
            {
                return Task.FromResult(new EngagementCartPricingResult(
                    true,
                    [],
                    new EngagementCartQuote(subtotal, 0, subtotal, [])));
            }

            EngagementCartDiscountAllocation[] allocations =
            [
                .. lines.Select(line => new EngagementCartDiscountAllocation(
                    line.ItemId,
                    (long)decimal.Round(
                        line.UnitPriceMinorUnits * line.Quantity * 0.04m,
                        0,
                        MidpointRounding.AwayFromZero)))
            ];
            long discount = allocations.Sum(allocation => allocation.AmountMinorUnits);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [],
                new EngagementCartQuote(
                    subtotal,
                    discount,
                    subtotal - discount,
                    [
                        new EngagementAppliedCartDiscount(
                DiscountId,
                "Volume 4%",
                "VOL4",
                discount,
                lines.Sum(line => line.Quantity),
                            allocations)
                    ])));
        }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc,
            int limit,
            DateTime? afterExpiresAtUtc = null,
            Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementReservationCommitResult(true, true, null));

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            BuildReservationAsync(orderId, customerId, customerCategoryIds, storeCategoryIds,
                paymentMethodId, couponCodes, lines, cancellationToken);

        private async Task<EngagementDiscountReservationResult> BuildReservationAsync(
            Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken)
        {
            ReserveCalls++;
            EngagementCartPricingResult quote = await QuoteCartAsync(customerId, customerCategoryIds,
                storeCategoryIds, couponCodes, lines, paymentMethodId, cancellationToken);
            return new EngagementDiscountReservationResult(true, null, Guid.NewGuid(), orderId, "Reserved",
                At.AddMinutes(30), false, quote.Quote);
        }
    }

    private sealed class GiftStock : IInventoryAvailabilityApi
    {
        public Guid? UnknownProductId { get; set; }
        public Guid? UnavailableProductId { get; set; }

        public Task<Result<IReadOnlyDictionary<Guid, decimal>>> GetAvailableQuantitiesAsync(
            Guid storeId, Guid branchId, IReadOnlyList<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, decimal>>(
                productIds.Where(id => id != UnknownProductId)
                    .ToDictionary(id => id, id => id == UnavailableProductId ? 0m : 1_000m)));

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId, IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class GiftIdentity : IIdentityUserDirectoryApi
    {
    }

    private sealed class PreviewCartRepository(Cart cart) : ICartCommandRepository
    {
        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(userId == cart.UserId && id == cart.Id ? cart : null);

        public Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Cart?> GetByOwnerScopeAsync(Guid userId, Guid customerId, Guid? storeId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemByOfferAsync(Guid cartId, Guid productId, Guid? vendorBranchId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemByVendorProductAsync(Guid cartId, Guid vendorProductId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Add(Cart cart) => throw new NotSupportedException();
        public void InsertItem(CartItem item) => throw new NotSupportedException();
        public void RemoveItem(CartItem item) => throw new NotSupportedException();
        public void RemoveItems(IEnumerable<CartItem> items) => throw new NotSupportedException();
        public Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
            Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Cart, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(Cart entity) => throw new NotSupportedException();
    }

    private sealed class PreviewPaymentMethods(PaymentMethod payment) : IPaymentMethodCommandRepository
    {
        public Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PaymentMethod>>([payment]);
        public Task<PaymentMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public void Add(PaymentMethod method) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<PaymentMethod, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(PaymentMethod entity) => throw new NotSupportedException();
    }

    private sealed class PreviewDeliveryMethods(DeliveryMethod delivery) : IDeliveryMethodCommandRepository
    {
        public Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeliveryMethod>>([delivery]);
        public Task<DeliveryMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public void Add(DeliveryMethod method) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<DeliveryMethod, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(DeliveryMethod entity) => throw new NotSupportedException();
    }

    private sealed class PreviewClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => At;
    }

    private sealed class DisabledStockReservationCoordinator : IOrderStockReservationCoordinator
    {
        public bool IsDistributorAtomicReservationEnabled => false;
        public Task<Result> ReserveAsync(Order order, IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> CancelBeforeDispatchAsync(Guid orderId, Guid? vendorOrderId, string reasonCode, string idempotencyKey, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
