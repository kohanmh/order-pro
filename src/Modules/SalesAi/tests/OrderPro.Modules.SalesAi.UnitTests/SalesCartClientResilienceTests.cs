using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Infrastructure.Http;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class SalesCartClientResilienceTests
{
    [Fact]
    public async Task AddProductsAsync_sends_customer_store_lines_and_idempotency_key()
    {
        var api = new CapturingApi(true);
        using ServiceProvider provider = new ServiceCollection().AddSingleton<IOrderingOfferCartApi>(api).BuildServiceProvider();
        var sut = new SalesCartClient(provider.GetRequiredService<IServiceScopeFactory>());
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        Assert.True(await sut.AddProductsAsync(customerId, storeId,
            [new SalesCartLine(productId, 2)], "offer-apply-1", TestContext.Current.CancellationToken));
        Assert.Equal(customerId, api.CustomerId);
        Assert.Equal(storeId, api.StoreId);
        Assert.Equal(new OrderingCartProductLine(productId, 2), Assert.Single(api.Lines));
        Assert.Equal("offer-apply-1", api.Key);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddProductsAsync_returns_false_for_provider_failure_and_timeout(bool throws)
    {
        var api = new CapturingApi(false) { Throws = throws };
        using ServiceProvider provider = new ServiceCollection().AddSingleton<IOrderingOfferCartApi>(api).BuildServiceProvider();
        var sut = new SalesCartClient(provider.GetRequiredService<IServiceScopeFactory>());
        Assert.False(await sut.AddProductsAsync(Guid.NewGuid(), Guid.NewGuid(),
            [new SalesCartLine(Guid.NewGuid(), 1)], "offer-apply-failed", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Invalid_input_is_not_forwarded()
    {
        var api = new CapturingApi(true);
        using ServiceProvider provider = new ServiceCollection().AddSingleton<IOrderingOfferCartApi>(api).BuildServiceProvider();
        var sut = new SalesCartClient(provider.GetRequiredService<IServiceScopeFactory>());
        Assert.False(await sut.AddProductsAsync(Guid.Empty, Guid.NewGuid(),
            [new SalesCartLine(Guid.NewGuid(), 1)], "offer-apply-invalid", TestContext.Current.CancellationToken));
        Assert.Equal(Guid.Empty, api.CustomerId);
    }

    private sealed class CapturingApi(bool success) : IOrderingOfferCartApi
    {
        public Guid CustomerId { get; private set; }
        public Guid StoreId { get; private set; }
        public IReadOnlyList<OrderingCartProductLine> Lines { get; private set; } = [];
        public string Key { get; private set; } = string.Empty;
        public bool Throws { get; init; }

        public Task<bool> AddOfferProductsAsync(Guid customerId, Guid storeId, IReadOnlyList<OrderingCartProductLine> lines,
            string idempotencyKey, CancellationToken cancellationToken = default)
        {
            CustomerId = customerId;
            StoreId = storeId;
            Lines = lines;
            Key = idempotencyKey;
            return Throws ? Task.FromException<bool>(new TaskCanceledException("fixture timeout")) : Task.FromResult(success);
        }
    }
}