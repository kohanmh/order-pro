using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Infrastructure.Http;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class InventoryStockClientFailClosedTests
{
    [Theory]
    [InlineData(ErrorType.Problem, InventoryStockStatus.Unknown)]
    [InlineData(ErrorType.Forbidden, InventoryStockStatus.Unauthorized)]
    [InlineData(ErrorType.Unauthorized, InventoryStockStatus.Unauthorized)]
    [InlineData(ErrorType.NotFound, InventoryStockStatus.Unknown)]
    public async Task Active_condition_fails_closed_when_inventory_returns_error(ErrorType type, InventoryStockStatus expected)
    {
        var client = new InventoryPublicApiStockClient(new Stub((_, _) =>
            Task.FromResult(Result.Failure<InventoryAssistantAvailability>(new Error("Inventory.Test", "Lookup failed", type)))));
        InventoryStockCheck check = await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.Equal(expected, check.Status);
        Assert.False(check.AllowsSend);
    }

    [Theory]
    [InlineData(0, InventoryStockStatus.Insufficient)]
    [InlineData(4, InventoryStockStatus.Confirmed)]
    public async Task Typed_quantity_controls_stock_condition(int available, InventoryStockStatus expected)
    {
        var client = new InventoryPublicApiStockClient(new Stub((id, _) =>
            Task.FromResult(Result.Success(new InventoryAssistantAvailability(id, available, 0, 0, available, 1)))));
        InventoryStockCheck check = await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.Equal(expected, check.Status);
        Assert.Equal(available > 0, check.AllowsSend);
    }

    [Fact]
    public async Task Timeout_is_not_in_stock()
    {
        var client = new InventoryPublicApiStockClient(new Stub((_, _) => throw new TimeoutException()));
        InventoryStockCheck check = await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
        Assert.Equal("stock_timeout", check.PublicReason);
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated()
    {
        var client = new InventoryPublicApiStockClient(new Stub((_, ct) => Task.FromCanceled<Result<InventoryAssistantAvailability>>(ct)));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.CheckAsync(Guid.NewGuid(), cts.Token));
    }

    [Fact]
    public async Task Missing_product_keeps_stock_condition_off_without_lookup()
    {
        var stub = new Stub((_, _) => throw new InvalidOperationException("Unexpected lookup"));
        var client = new InventoryPublicApiStockClient(stub);
        InventoryStockCheck check = await client.CheckAsync(null, TestContext.Current.CancellationToken);
        Assert.Equal(InventoryStockStatus.ConditionOff, check.Status);
        Assert.Equal(0, stub.Calls);
    }

    private sealed class Stub(Func<Guid, CancellationToken, Task<Result<InventoryAssistantAvailability>>> lookup) : IInventoryAssistantApi
    {
        public int Calls { get; private set; }
        public Task<Result<InventoryAssistantAvailability>> GetAdminAvailabilityAsync(Guid productId, CancellationToken cancellationToken)
        {
            Calls++;
            return lookup(productId, cancellationToken);
        }
        public Task<Result<InventoryAssistantIncoming>> GetCustomerIncomingAsync(Guid? productId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<InventoryCustomerAvailability>>> GetCustomerAvailabilityAsync(Guid storeId, Guid? vendorBranchId, IReadOnlyList<Guid> productIds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}