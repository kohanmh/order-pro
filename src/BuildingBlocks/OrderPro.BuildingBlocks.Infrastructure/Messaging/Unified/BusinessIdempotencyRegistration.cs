using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Clock;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public static class BusinessIdempotencyRegistration
{
    public static IServiceCollection AddModuleBusinessIdempotency<TModule, TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => !descriptor.IsKeyedService
            && descriptor.ServiceType == typeof(IBusinessIdempotencyStore<TModule>)))
        {
            throw new InvalidOperationException($"Business idempotency is already registered for {typeof(TModule).Name}.");
        }

        services.TryAddScoped<ModuleIdempotencyStore<TDbContext>>();
        services.AddScoped<IBusinessIdempotencyStore<TModule>, ScopedBusinessIdempotencyStore<TModule, TDbContext>>();
        return services;
    }

    public static IServiceCollection AddModuleBusinessIdempotency<TModule, TDbContext, TPolicy>(this IServiceCollection services)
        where TDbContext : DbContext where TPolicy : class, IIdempotencyPolicy<TModule>
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IBusinessIdempotencyStore<TModule>)
            || descriptor.ServiceType == typeof(IBusinessIdempotency<TModule>)
            || descriptor.ServiceType == typeof(IIdempotencyPolicy<TModule>)
            || descriptor.ServiceType == typeof(ModuleIdempotencyStore<TDbContext>)))
        {
            throw new InvalidOperationException($"Business idempotency is already registered for {typeof(TModule).Name}.");
        }
        return services.AddModuleBusinessIdempotency<TModule, TDbContext>().AddModuleIdempotentExecutor<TModule, TPolicy>();
    }

    public static IServiceCollection AddModuleIdempotentExecutor<TModule, TPolicy>(this IServiceCollection services)
        where TPolicy : class, IIdempotencyPolicy<TModule>
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IBusinessIdempotency<TModule>) || descriptor.ServiceType == typeof(IIdempotencyPolicy<TModule>)))
        {
            throw new InvalidOperationException($"Business idempotency executor is already registered for {typeof(TModule).Name}.");
        }
        services.TryAddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<IIdempotencyPolicy<TModule>, TPolicy>();
        services.AddScoped<IBusinessIdempotency<TModule>, GenericBusinessIdempotency<TModule>>();
        return services;
    }

    private sealed class ScopedBusinessIdempotencyStore<TModule, TDbContext>(ModuleIdempotencyStore<TDbContext> store)
        : IBusinessIdempotencyStore<TModule> where TDbContext : DbContext
    {
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            store.InspectAsync(request, cancellationToken);

        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
            store.InspectBatchAsync(requests, cancellationToken);

        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            store.ReserveAsync(request, cancellationToken);

        public Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
            store.ReserveBatchAsync(requests, cancellationToken);

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            store.Complete(reservation, resourceId, completedUtc, payload);

        public Guid GetOwningTransactionId() => store.GetOwningTransactionId();

        public Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken cancellationToken) =>
            store.ReleaseFailedBatchItemAsync(reservation, cancellationToken);

        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion) =>
            store.CompleteVersioned(reservation, completion);
    }
}
