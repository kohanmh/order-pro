using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Ordering.Application.Capabilities.Queries.GetServiceCapabilities;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Presentation;
using OrderPro.Modules.Ordering.Presentation.Carts;
using OrderPro.Modules.Ordering.Presentation.Driver;
using OrderPro.Modules.Ordering.Presentation.Orders;
using OrderPro.Modules.Ordering.Presentation.Returns;
using OrderPro.Modules.Ordering.Presentation.Routing;
using OrderPro.Modules.Ordering.Presentation.Shipments;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.ContractTests;

public sealed class ApiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [Fact]
    public void CartDiscountSuggestionUsesCustomerSafeProductAndSavingsContract()
    {
        var response = new CartDiscountSuggestionResponse(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Product",
            "SKU-1",
            Guid.NewGuid(),
            Guid.NewGuid(),
            5,
            8,
            3,
            100_000,
            15m,
            45_000,
            255_000,
            300_000,
            300_000,
            12,
            "row-version",
            [new CartDiscountSuggestionBenefitResponse(
                Guid.NewGuid(),
                "Second product",
                15m,
                90_000,
                ["Combo discount"])],
            [new CartDiscountSuggestionActionResponse(
                Guid.NewGuid(),
                "Second product",
                Guid.NewGuid(),
                0,
                2,
                2)],
            [new CartDiscountSuggestionReasonResponse(
                CartDiscountSuggestionReasonTypes.BasketCombo,
                Guid.NewGuid(),
                "Combo discount",
                [new CartDiscountSuggestionReasonProductResponse(
                    Guid.NewGuid(),
                    "Existing product",
                    1,
                    1)],
                [new CartDiscountSuggestionReasonProductResponse(
                    Guid.NewGuid(),
                    "Second product",
                    0,
                    2)],
                [Guid.NewGuid()])]);

        string json = JsonSerializer.Serialize(response, SerializerOptions);

        Assert.Contains("\"suggestionId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"productId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"vendorProductId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"suggestedQuantity\":3", json, StringComparison.Ordinal);
        Assert.Contains("\"currentQuantity\":5", json, StringComparison.Ordinal);
        Assert.Contains("\"targetQuantity\":8", json, StringComparison.Ordinal);
        Assert.Contains("\"discountPercent\":15", json, StringComparison.Ordinal);
        Assert.Contains("\"additionalPurchaseMinorUnits\":300000", json, StringComparison.Ordinal);
        Assert.Contains("\"savingsMinorUnits\":45000", json, StringComparison.Ordinal);
        Assert.Contains("\"finalPriceMinorUnits\":255000", json, StringComparison.Ordinal);
        Assert.Contains("\"additionalSpendMinorUnits\":300000", json, StringComparison.Ordinal);
        Assert.Contains("\"benefits\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"productName\":\"Second product\"", json, StringComparison.Ordinal);
        Assert.Contains("\"discountPercent\":15", json, StringComparison.Ordinal);
        Assert.Contains("\"discountAmountMinorUnits\":90000", json, StringComparison.Ordinal);
        Assert.Contains("\"discountNames\":[\"Combo discount\"]", json, StringComparison.Ordinal);
        Assert.Contains("\"actions\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"suggestedQuantity\":2", json, StringComparison.Ordinal);
        Assert.Contains("\"reasons\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"basket_combo\"", json, StringComparison.Ordinal);
        Assert.Contains("\"requiredProducts\":[", json, StringComparison.Ordinal);
        Assert.DoesNotContain("customerId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("storeId", json, StringComparison.OrdinalIgnoreCase);

        var collective = new CartDiscountSuggestionReasonResponse(
            CartDiscountSuggestionReasonTypes.CollectiveCondition,
            Guid.NewGuid(),
            "Carton plan",
            [new CartDiscountSuggestionReasonProductResponse(
                Guid.NewGuid(),
                "Existing product",
                4,
                4)],
            [new CartDiscountSuggestionReasonProductResponse(
                Guid.NewGuid(),
                "Second product",
                0,
                10)],
            [Guid.NewGuid()],
            0.33m,
            1.00m,
            3m);
        string collectiveJson = JsonSerializer.Serialize(collective, SerializerOptions);
        Assert.Contains("\"type\":\"collective_condition\"", collectiveJson, StringComparison.Ordinal);
        Assert.Contains("\"currentCartonShare\":", collectiveJson, StringComparison.Ordinal);
        Assert.Contains("\"targetCartonShare\":", collectiveJson, StringComparison.Ordinal);
        Assert.Contains("\"tierPercent\":", collectiveJson, StringComparison.Ordinal);

        CartDiscountSuggestionReasonResponse fixedCollective = collective with
        {
            TierPercent = null,
            TierFixedAmountMinorUnits = 50_000
        };
        string fixedCollectiveJson = JsonSerializer.Serialize(fixedCollective, SerializerOptions);
        Assert.Contains("\"tierFixedAmountMinorUnits\":50000", fixedCollectiveJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\"tierPercent\":3", fixedCollectiveJson, StringComparison.Ordinal);
    }

    [Fact]
    public void CartDiscountSuggestionsPageFailedBranchesAreAdditive()
    {
        var branchId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        string emptyJson = JsonSerializer.Serialize(
            CartDiscountSuggestionsPageResponse.Ok([]),
            SerializerOptions);
        Assert.Contains("\"status\":\"ok\"", emptyJson, StringComparison.Ordinal);
        Assert.Contains("\"suggestions\":[]", emptyJson, StringComparison.Ordinal);
        Assert.Contains("\"blockedItems\":[]", emptyJson, StringComparison.Ordinal);
        Assert.Contains("\"failedVendorBranchIds\":[]", emptyJson, StringComparison.Ordinal);

        string partialJson = JsonSerializer.Serialize(
            CartDiscountSuggestionsPageResponse.Ok([], [branchId]),
            SerializerOptions);
        Assert.Contains(
            "\"failedVendorBranchIds\":[\"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee\"]",
            partialJson,
            StringComparison.Ordinal);
        Assert.Contains("\"status\":\"ok\"", partialJson, StringComparison.Ordinal);

        CartDiscountSuggestionsPageResponse? missing = JsonSerializer.Deserialize<CartDiscountSuggestionsPageResponse>(
            """{"status":"unavailable","suggestions":[],"blockedItems":[]}""",
            SerializerOptions);
        Assert.NotNull(missing);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusUnavailable, missing.Status);
        Assert.Empty(missing.Suggestions);
        Assert.Empty(missing.BlockedItems);
        Assert.Empty(missing.FailedVendorBranchIds);
    }

    [Fact]
    public void VisitorOrderScopeCannotBeBroadenedByQueryParameters()
    {
        var subjectId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var claims = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", subjectId.ToString()),
            new Claim(VisitorStoreSessionContract.ActorClaim, Guid.NewGuid().ToString()),
            new Claim(VisitorStoreSessionContract.VisitClaim, Guid.NewGuid().ToString()),
            new Claim(VisitorStoreSessionContract.CustomerClaim, customerId.ToString()),
            new Claim(VisitorStoreSessionContract.StoreClaim, storeId.ToString())
        ]));

        (Guid? scopedCustomerId, Guid? scopedStoreId, bool filterByCreator) = CurrentUser.GetOrderScope(
            claims,
            Guid.NewGuid(),
            Guid.NewGuid());

        Assert.Equal(customerId, scopedCustomerId);
        Assert.Equal(storeId, scopedStoreId);
        Assert.True(filterByCreator);
    }

    [Fact]
    public void CustomerOrderScopeIncludesEveryCreatorForTheSelectedStore()
    {
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var claims = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", Guid.NewGuid().ToString())
        ]));

        (Guid? scopedCustomerId, Guid? scopedStoreId, bool filterByCreator) =
            CurrentUser.GetOrderScope(claims, customerId, storeId);

        Assert.Equal(customerId, scopedCustomerId);
        Assert.Equal(storeId, scopedStoreId);
        Assert.False(filterByCreator);
    }

    [Fact]
    public void UnifiedEnvelopeUsesCamelCaseContract()
    {
        var data = new ServiceCapabilityResponse(
            "Ordering",
            ["sample"],
            "OrderingDatabase",
            "eventual");

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        Assert.Contains("\"service\":\"Ordering\"", json, StringComparison.Ordinal);
        Assert.Contains("\"dataOwnership\":\"OrderingDatabase\"", json, StringComparison.Ordinal);
        Assert.Contains("\"capabilities\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateOrderLineCarriesPricingSnapshotWithoutInventoryDatabaseFields()
    {
        var pricedAt = new DateTime(2026, 8, 18, 10, 0, 0, DateTimeKind.Utc);
        var priceId = Guid.NewGuid();
        var line = new CartItemResponse(
            Guid.NewGuid(),
            new CartProductRef(Guid.NewGuid(), "آبمیوه", "Piece", "عدد"),
            Guid.NewGuid(),
            new CartPriceRef(priceId, 125_000),
            4,
            1,
            0,
            1,
            1,
            125_000,
            500_000,
            "IRR",
            pricedAt,
            pricedAt.AddMinutes(-5),
            pricedAt.AddMinutes(5),
            "AQID",
            [new CartLineAppliedDiscountResponse(
                Guid.NewGuid(),
                "تخفیف ترکیبی",
                "D023",
                15m,
                75_000)]);

        string json = JsonSerializer.Serialize(line, SerializerOptions);

        Assert.Contains("\"vendorProductId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"product\":", json, StringComparison.Ordinal);
        Assert.Contains("\"unit\":\"Piece\"", json, StringComparison.Ordinal);
        Assert.Contains("\"displayUnit\":\"عدد\"", json, StringComparison.Ordinal);
        Assert.Contains("\"price\":", json, StringComparison.Ordinal);
        Assert.Contains("\"basePrice\":", json, StringComparison.Ordinal);
        Assert.Contains("\"discountPrice\":", json, StringComparison.Ordinal);
        Assert.Contains("\"finalPrice\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"productId\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"priceId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"pricedAtUtc\":", json, StringComparison.Ordinal);
        Assert.Contains("\"appliedDiscounts\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"تخفیف ترکیبی\"", json, StringComparison.Ordinal);
        Assert.Contains("\"percent\":15", json, StringComparison.Ordinal);
        Assert.Contains("\"amountMinorUnits\":75000", json, StringComparison.Ordinal);
        Assert.DoesNotContain("stockId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("reservationId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreateOrderDoesNotAcceptTenantFromJson()
    {
        var request = new CheckoutCart.Request
        {
            PaymentMethodId = Guid.NewGuid(),
            DeliveryMethodId = Guid.NewGuid(),
            CartRowVersion = "AQID",
            IdempotencyKey = "checkout-1"
        };

        string json = JsonSerializer.Serialize(request, SerializerOptions);

        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TenantId", typeof(CheckoutCart.Request).GetProperties().Select(x => x.Name));
        Assert.DoesNotContain("TenantId", typeof(CheckoutCartCommand).GetProperties().Select(x => x.Name));
    }

    [Fact]
    public void StateContractCarriesConcurrencyAndReplay()
    {
        string json = JsonSerializer.Serialize(
            new OrderStateResponse(Guid.NewGuid(), "Approved", "AQID", true),
            SerializerOptions);
        Assert.Contains("\"rowVersion\":\"AQID\"", json, StringComparison.Ordinal);
        Assert.Contains("\"isReplay\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public void RoutingMutationIsTenantFreeAndIdempotent()
    {
        var request = new CreateDeliveryRoute.Request(
            "RT-1",
            Guid.NewGuid(),
            new DateOnly(2026, 8, 20),
            Guid.NewGuid(),
            "VAN",
            [new RouteStopRequest(Guid.NewGuid(), 1)],
            "client-op");
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("createdBy", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("address", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("recipient", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\":\"client-op\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ShipmentCarriesAllocationSnapshotsWithoutTenant()
    {
        var request = new CreateShipment.Request
        {
            ShipmentNumber = "SH-1",
            OrderId = Guid.NewGuid(),
            RouteStopId = null,
            WarehouseId = Guid.NewGuid(),
            WarehouseCode = "WH",
            Items =
            [
                new CreateShipment.Item
                {
                    OrderLineId = Guid.NewGuid(),
                    SubstitutionId = null,
                    Quantity = 2,
                    Allocations =
                    [
                        new CreateShipment.Allocation
                        {
                            ReservationId = Guid.NewGuid(),
                            Quantity = 2,
                            LotNumber = "LOT",
                            ExpiresAt = null,
                            UnitCostMinorUnits = 100
                        }
                    ]
                }
            ],
            IdempotencyKey = "op"
        };
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"lotNumber\":\"LOT\"", json, StringComparison.Ordinal);
        Assert.Contains("\"unitCostMinorUnits\":100", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ReturnReceiptUsesOpaqueInventoryLotReferencesAndNoTenant()
    {
        var request = new CreateReturnReceipt.Request
        {
            ReceiptNumber = "RR-1",
            WarehouseId = Guid.NewGuid(),
            Lines =
            [
                new CreateReturnReceipt.Line
                {
                    ReturnItemId = Guid.NewGuid(),
                    Quantity = 1,
                    InspectedCondition = "Sellable",
                    OriginalLotId = Guid.NewGuid(),
                    ReceivedLotId = Guid.NewGuid(),
                    Notes = ""
                }
            ],
            IdempotencyKey = "op"
        };
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"originalLotId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"receivedLotId\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CartItemRequestCannotSupplyPrice()
    {
        string json = JsonSerializer.Serialize(
            new UpsertCartItem.Request
            {
                VendorProductId = Guid.NewGuid(),
                Quantity = 2,
                IdempotencyKey = "op",
                ExpectedCartRowVersion = "cart-version",
                MutationSource = "discount_suggestion"
            },
            SerializerOptions);
        Assert.DoesNotContain("price", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"vendorProductId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"expectedCartRowVersion\":\"cart-version\"", json, StringComparison.Ordinal);
        Assert.Contains("\"mutationSource\":\"discount_suggestion\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CartMutationContractsAreTenantFreeAndIdempotent()
    {
        string add = JsonSerializer.Serialize(
            new AddCartItem.Request { ProductId = Guid.NewGuid(), Quantity = 6, IdempotencyKey = "add-1" },
            SerializerOptions);
        string operation = JsonSerializer.Serialize(
            new ClearCart.Request { IdempotencyKey = "clear-1" },
            SerializerOptions);
        string group = JsonSerializer.Serialize(
            new ClearCartGroup.Request { VendorBranchId = Guid.NewGuid(), IdempotencyKey = "group-1" },
            SerializerOptions);
        Assert.DoesNotContain("tenant", add, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenant", operation, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenant", group, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\":\"add-1\"", add, StringComparison.Ordinal);
        Assert.Contains("\"idempotencyKey\":\"clear-1\"", operation, StringComparison.Ordinal);
        Assert.Contains("\"vendorBranchId\":", group, StringComparison.Ordinal);
    }

    [Fact]
    public void CartItemResponseExposesTrustedQuantityRuleSnapshots()
    {
        var dto = new CartItemResponse(
            Guid.NewGuid(),
            new CartProductRef(Guid.NewGuid(), "آبمیوه"),
            Guid.NewGuid(),
            new CartPriceRef(Guid.NewGuid(), 100),
            12,
            6,
            48,
            6,
            10,
            100,
            1200,
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow.AddMinutes(-1),
            null,
            "AQID");
        string json = JsonSerializer.Serialize(dto, SerializerOptions);
        Assert.Contains("\"productMinimumQuantity\":6", json, StringComparison.Ordinal);
        Assert.Contains("\"productMaximumQuantity\":48", json, StringComparison.Ordinal);
        Assert.Contains("\"packSize\":6", json, StringComparison.Ordinal);
        Assert.Contains("\"offerMinimumQuantity\":10", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ReorderAcceptsOnlyStoreAndIdempotencyContext()
    {
        string json = JsonSerializer.Serialize(
            new ReorderOrder.Request(Guid.NewGuid(), "reorder-1"),
            SerializerOptions);
        Assert.Contains("\"storeId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"idempotencyKey\":\"reorder-1\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("user", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("price", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("quantity", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CouponValidationCannotSupplyDiscountOrAudienceFacts()
    {
        string json = JsonSerializer.Serialize(
            new ValidateCartCoupon.Request { Code = "SAVE", CartRowVersion = "AQID", IdempotencyKey = "coupon-1" },
            SerializerOptions);
        Assert.Contains("\"code\":\"SAVE\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("customer", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("discount", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("amount", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DriverStopOutcomeCannotChooseActionOrIdentity()
    {
        var request = new DriverStopOutcomeRequest("sig/key", null, 35.7m, 51.4m, null, "AQID", "stop-1");
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("action", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("driver", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\":\"stop-1\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Action", typeof(DriverStopOutcomeRequest).GetProperties().Select(x => x.Name));
        Assert.DoesNotContain("DriverId", typeof(DriverStopOutcomeRequest).GetProperties().Select(x => x.Name));
        Assert.Contains(nameof(CompleteRouteStop.Request.Action), typeof(CompleteRouteStop.Request).GetProperties().Select(x => x.Name));
    }

    [Fact]
    public void AddProductsCannotChooseOfferPriceOrTenant()
    {
        string json = JsonSerializer.Serialize(
            new AddProductsToCart.Request
            {
                CustomerId = Guid.NewGuid(),
                StoreId = Guid.NewGuid(),
                Lines = [new ProductCartLine(Guid.NewGuid(), 7)],
                IdempotencyKey = "usual-1"
            },
            SerializerOptions);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("vendor", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("price", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"quantity\":7", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckoutRequestCannotSupplyDiscountOrAudienceFacts()
    {
        string json = JsonSerializer.Serialize(
            new CheckoutCart.Request
            {
                CartRowVersion = "AQID",
                IdempotencyKey = "checkout-1"
            },
            SerializerOptions);
        Assert.DoesNotContain("discount", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("category", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CartResponseGroupsLinesByVendorBranch()
    {
        var productId = Guid.NewGuid();
        var priceId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var vendorBranchId = Guid.NewGuid();
        var line = new CartItemResponse(
            Guid.NewGuid(),
            new CartProductRef(productId, "آبمیوه"),
            Guid.NewGuid(),
            new CartPriceRef(priceId, 125_000),
            2,
            1,
            0,
            1,
            1,
            125_000,
            250_000,
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow,
            null,
            "AQID");
        var cart = new CartResponse(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            250_000,
            0,
            250_000,
            "IRR",
            "AQID",
            false,
            [
                new CartVendorBranchResponse(
                    vendorId,
                    "شرکت گلپخش",
                    vendorBranchId,
                    "شعبه تهران",
                    [line],
                    250_000,
                    0,
                    0,
                    250_000)
            ]);

        string json = JsonSerializer.Serialize(cart, SerializerOptions);

        Assert.Contains("\"vendorBranches\":", json, StringComparison.Ordinal);
        Assert.Contains("\"price\":", json, StringComparison.Ordinal);
        Assert.Contains("\"basePrice\":", json, StringComparison.Ordinal);
        Assert.Contains("\"discountPrice\":", json, StringComparison.Ordinal);
        Assert.Contains("\"finalPrice\":", json, StringComparison.Ordinal);
        Assert.Contains("\"vendorName\":\"شرکت گلپخش\"", json, StringComparison.Ordinal);
        Assert.Contains("\"vendorBranchName\":\"شعبه تهران\"", json, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"آبمیوه\"", json, StringComparison.Ordinal);
        int vendorBranchesAt = json.IndexOf("\"vendorBranches\":", StringComparison.Ordinal);
        Assert.True(vendorBranchesAt > 0);
        Assert.DoesNotContain("\"items\":[", json[..vendorBranchesAt], StringComparison.Ordinal);
        Assert.DoesNotContain("\"productId\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"priceId\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"groups\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckoutPreviewExposesVendorScopedMethods()
    {
        var method = new CheckoutMethodRef(Guid.NewGuid(), "Van");
        var preview = new CheckoutPreviewResponse(
            Guid.NewGuid(),
            "AQID",
            0,
            0,
            0,
            0,
            0,
            "IRR",
            [],
            [],
            [],
            [],
            [method]);
        string json = JsonSerializer.Serialize(preview, SerializerOptions);
        Assert.Contains("\"paymentMethods\":", json, StringComparison.Ordinal);
        Assert.Contains("\"deliveryMethods\":", json, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"Van\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"code\":", json, StringComparison.Ordinal);
    }
}
