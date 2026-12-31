using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.PublicApi;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.UnitTests.Deliveries;

public sealed class NotificationApiTests
{
    [Fact]
    public async Task Public_api_uses_the_existing_enqueue_command_and_preserves_idempotency()
    {
        var deliveries = new MemoryDeliveries();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(NotificationApi).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<IDeliveryCommandRepository>(deliveries);
        services.AddSingleton<IUnitOfWork, MemoryUnitOfWork>();
        services.AddScoped<INotificationApi, NotificationApi>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        INotificationApi api = scope.ServiceProvider.GetRequiredService<INotificationApi>();
        CancellationToken token = TestContext.Current.CancellationToken;

        Result<int> first = await api.EnqueueOtpAsync(["09123456789"], "123456", "synthetic-otp", token);
        Result<int> replay = await api.EnqueueOtpAsync(["09123456789"], "123456", "synthetic-otp", token);
        Result<int> conflict = await api.EnqueueOtpAsync(["09123456789"], "654321", "synthetic-otp", token);

        Assert.True(first.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.Equal(1, first.Value);
        Delivery delivery = Assert.Single(deliveries.Items);
        Assert.Equal("synthetic-otp:0", delivery.IdempotencyKey);
        Assert.Equal(NotificationPurpose.Transactional, delivery.Purpose);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal("09123456789", delivery.Destination);
        Assert.True(conflict.IsFailure);
        Assert.Equal(NotificationErrors.IdempotencyConflict.Code, conflict.Error.Code);
    }

    [Fact]
    public async Task Public_api_retains_command_validation_before_persistence()
    {
        var deliveries = new MemoryDeliveries();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(NotificationApi).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<IDeliveryCommandRepository>(deliveries);
        services.AddSingleton<IUnitOfWork, MemoryUnitOfWork>();
        services.AddScoped<INotificationApi, NotificationApi>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        Result<int> result = await scope.ServiceProvider.GetRequiredService<INotificationApi>()
            .EnqueueOtpAsync([], "", "", TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Empty(deliveries.Items);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class MemoryDeliveries : IDeliveryCommandRepository
    {
        public List<Delivery> Items { get; } = [];
        public Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.IdempotencyKey == idempotencyKey));
        public Task<Delivery?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Id == id));
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Delivery, bool>> predicate,
            CancellationToken cancellationToken = default) => Task.FromResult(Items.Any(predicate.Compile()));
        public void Add(Delivery delivery) => Items.Add(delivery);
        public void Delete(Delivery delivery) => Items.Remove(delivery);
    }

    private sealed class MemoryUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Result> SaveAsync(Error conflictError, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }
}
