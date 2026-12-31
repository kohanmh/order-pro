using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.IntegrationTests;

internal static class OrderingPersistenceFixture
{
    // Tests own the lifetime of the explicitly created DbContext; do not let
    // a temporary DI scope dispose it while the repository is still in use.
    internal static CommandRepositoryContext<OrderingDbContext> RepositoryContext(OrderingDbContext context) => new(context);
    internal static IDapperQueryExecutor<OrderingQueryModule> QueryExecutor(IDbConnectionFactory connections) =>
        new DapperQueryExecutor<OrderingQueryModule>(connections,
            new ModuleQueryOptions<OrderingQueryModule>("ordering", "ordering", 30, 500) { EnforceSchemaOwnership = true },
            NullLogger<DapperQueryExecutor<OrderingQueryModule>>.Instance, null);
    internal static IBusinessIdempotency<OrderingWriteModule> Idempotency(OrderingDbContext context) =>
        new GenericBusinessIdempotency<OrderingWriteModule>(new Store(context), new OrderingIdempotencyPolicy(), new DateTimeProvider());

    private sealed class Store(OrderingDbContext context) : IBusinessIdempotencyStore<OrderingWriteModule>
    {
        private readonly ModuleIdempotencyStore<OrderingDbContext> store = new(context);
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) => store.InspectAsync(request, cancellationToken);
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) => store.ReserveAsync(request, cancellationToken);
        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            store.Complete(reservation, resourceId, completedUtc, payload);
        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion) =>
            store.CompleteVersioned(reservation, completion);
        public Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken cancellationToken) =>
            store.ReleaseFailedBatchItemAsync(reservation, cancellationToken);
    }
}