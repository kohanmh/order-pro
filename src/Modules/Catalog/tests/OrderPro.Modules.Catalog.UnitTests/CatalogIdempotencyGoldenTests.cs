using System.Reflection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Testing;

namespace OrderPro.Modules.Catalog.UnitTests;

public sealed class CatalogIdempotencyGoldenTests
{

    [Fact]
    public async Task Migrated_handlers_reserve_the_exact_committed_golden_receipts()
    {
        Type[] handlers = [.. System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application").GetTypes()
            .Where(type => type.GetConstructors().Any(ctor => ctor.GetParameters().Any(parameter =>
                parameter.ParameterType == typeof(IBusinessIdempotency<CatalogWriteModule>))))
            .OrderBy(type => type.Name, StringComparer.Ordinal)];
        Assert.Equal(24, handlers.Length);
        foreach (Type handler in handlers)
        {
            ConstructorInfo constructor = Assert.Single(handler.GetConstructors());
            var store = new GoldenStore();
            object?[] arguments = constructor.GetParameters().Select<ParameterInfo, object?>(parameter => parameter.ParameterType switch
            {
                Type t when t == typeof(IBusinessIdempotency<CatalogWriteModule>) => new GenericBusinessIdempotency<CatalogWriteModule>(store, new CatalogIdempotencyPolicy(), new GoldenClock()),
                Type t when t == typeof(IUnitOfWork) => new GoldenUnitOfWork(),
                Type t when t == typeof(ICatalogMutationActor) => new GoldenActor(),
                _ => null
            }).ToArray();
            object instance = constructor.Invoke(arguments);
            MethodInfo handle = handler.GetMethod("Handle")!;
            Task result = Assert.IsAssignableFrom<Task>(handle.Invoke(instance, [CatalogReceiptVectors.Command(handle.GetParameters()[0].ParameterType), TestContext.Current.CancellationToken]));
            await result;
            BusinessIdempotencyRequest request = Assert.Single(store.Requests);
            Assert.Equal(("catalog-mutation", "global", "Golden-Key", CatalogReceiptVectors.Fingerprints[handler.Name]),
                (request.Identity.OperationName, request.Identity.ScopeKey, request.Identity.Key, request.Fingerprint));
            Result outcome = Assert.IsAssignableFrom<Result>(result.GetType().GetProperty("Result")!.GetValue(result));
            Assert.True(outcome.IsSuccess, outcome.Error.Code);
        }
    }

    private sealed class GoldenClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class GoldenActor : ICatalogMutationActor
    {
        public string GetActor() => CatalogReceiptVectors.ActorId;
    }

    private sealed class GoldenStore : IBusinessIdempotencyStore<CatalogWriteModule>
    {
        public List<BusinessIdempotencyRequest> Requests { get; } = [];
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, CatalogReceiptVectors.ResourceId) { ResultVersion = 1 });
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new NotSupportedException();
    }

    private sealed class GoldenUnitOfWork : IUnitOfWork
    {
        public Task<Result> ExecuteInTransactionAsync(Func<CancellationToken, Task<Result>> stageChanges,
            Error concurrencyError, Error conflictError, CancellationToken cancellationToken) => stageChanges(cancellationToken);

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void ClearChanges() => throw new NotSupportedException();
    }
}
