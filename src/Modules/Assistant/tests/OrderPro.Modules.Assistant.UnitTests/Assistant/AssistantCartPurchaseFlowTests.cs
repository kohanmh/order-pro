using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Infrastructure.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantCartPurchaseFlowTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid PowderId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MissingId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid BranchId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Suggest_check_one_carton_then_add_available_sends_base_quantities_12_and_4()
    {
        var catalog = new FakeCatalog();
        var pricing = new FakePricing();
        var ordering = new FakeOrdering();
        var http = new FakeHttp();
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            [OilId, PowderId, MissingId],
            [OilId, PowderId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}","{{PowderId}}","{{MissingId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            catalog,
            pricing,
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("\"baseQuantity\":12", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"baseQuantity\":4", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains($"\"productId\":\"{MissingId}\"", checkedAvailability.Value, StringComparison.OrdinalIgnoreCase);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            pricing,
            ordering,
            http,
            [
                (OilId, 1m, AssistantQuantityUnit.Carton),
                (PowderId, 1m, AssistantQuantityUnit.Carton),
                (MissingId, 1m, AssistantQuantityUnit.Carton)
            ],
            scope,
            "idem-1",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.NotNull(ordering.LastLines);
        Assert.Equal(2, ordering.LastLines.Count);
        Assert.Contains(ordering.LastLines, line => line.ProductId == OilId && line.Quantity == 12);
        Assert.Contains(ordering.LastLines, line => line.ProductId == PowderId && line.Quantity == 4);
        Assert.DoesNotContain(ordering.LastLines, line => line.ProductId == MissingId);
        Assert.True(ordering.AllowPartial);
        Assert.Contains("insufficient_stock", added.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"addedQuantity\":12", added.Value, StringComparison.Ordinal);
        Assert.Contains("\"addedQuantity\":4", added.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_rejects_product_not_in_shown_list()
    {
        var unrelated = Guid.Parse("99999999-9999-9999-9999-999999999999");
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            new FakeOrdering(),
            new FakeHttp(),
            [(unrelated, 1m, AssistantQuantityUnit.Carton)],
            new AssistantToolScope(
                Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token", [OilId], [OilId]),
            "idem-2",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Contains("not_in_shown_list", added.Value, StringComparison.Ordinal);
    }

    private sealed class FakeCatalog : IAssistantCatalogClient
    {
        public Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
            string bearer, Guid customerId, Guid storeId, string query, int limit, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<AssistantProductHit>>([]));

        public Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<Guid> productIds,
            CancellationToken cancellationToken)
        {
            var map = new Dictionary<Guid, AssistantProductPackaging>
            {
                [OilId] = new(OilId, "روغن اویلا", 12, 1),
                [PowderId] = new(PowderId, "پودر بینگو", 4, 1),
                [MissingId] = new(MissingId, "پودر اکتیو", 4, 1)
            };
            return Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(map));
        }
    }

    private sealed class FakePricing : IAssistantPricingClient
    {
        public Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<AssistantProductHit> products,
            CancellationToken cancellationToken) =>
            Task.FromResult(products);

        public Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<AssistantResolvedOffer> offers =
            [
                .. lines.Select(line => line.ProductId == MissingId
                    ? new AssistantResolvedOffer(line.ProductId, line.Quantity, BranchId, null, null)
                    : new AssistantResolvedOffer(line.ProductId, line.Quantity, BranchId, Guid.NewGuid(), null))
            ];
            return Task.FromResult(offers);
        }
    }

    private sealed class FakeOrdering : IAssistantOrderingClient
    {
        public IReadOnlyList<(Guid ProductId, int Quantity)>? LastLines { get; private set; }
        public bool AllowPartial { get; private set; }

        public Task<Result<string>> GetCartAsync(
            string bearer, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("""{"items":[]}"""));

        public Task<Result<string>> AddProductsAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            string idempotencyKey,
            CancellationToken cancellationToken,
            bool allowPartialStockFailures = false)
        {
            LastLines = lines;
            AllowPartial = allowPartialStockFailures;
            string json = JsonSerializer.Serialize(new
            {
                success = true,
                added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
                skipped = Array.Empty<object>()
            });
            return Task.FromResult(Result.Success(json));
        }

        public Task<Result<string>> RemoveFromCartAsync(
            string bearer, Guid customerId, Guid storeId, Guid productId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> GetRecentOrdersAsync(
            string bearer, Guid customerId, Guid storeId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("[]"));
    }

    private sealed class FakeHttp : IAssistantHttpGateway
    {
        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            Guid productId = OilId;
            if (path.Contains(PowderId.ToString("D"), StringComparison.OrdinalIgnoreCase))
            {
                productId = PowderId;
            }
            else if (path.Contains(MissingId.ToString("D"), StringComparison.OrdinalIgnoreCase))
            {
                productId = MissingId;
            }

            decimal available = productId == MissingId ? 0m : 100m;
            string json = $$"""{"productId":"{{productId}}","storeId":"{{StoreId}}","available":{{available}},"inStock":{{(available > 0).ToString().ToLowerInvariant()}}}""";
            return Task.FromResult(Result.Success(json));
        }
    }
}
