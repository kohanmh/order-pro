using System.Globalization;
using System.Reflection;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Testing;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class InventoryIdempotencyGoldenTests
{
    [Fact]
    public async Task Inventory_commands_preserve_the_pre_migration_receipt_identity_and_fingerprints()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            foreach (CultureInfo culture in new[] { CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("fa-IR") })
            {
                CultureInfo.CurrentCulture = culture;
                object[] commands = InventoryReceiptVectors.Commands(" Golden-Key ");
                Assert.Equal(InventoryReceiptVectors.Fingerprints.Count, commands.Length);
                foreach (object command in commands)
                {
                    var store = new GoldenStore();
                    var transaction = new GoldenUnitOfWork();
                    Type commandType = command.GetType();
                    Type handlerType = commandType.Assembly.GetType(commandType.FullName + "Handler", throwOnError: true)!;
                    object handler = Construct(handlerType, store, transaction);
                    MethodInfo handle = handlerType.GetMethod("Handle")!;
                    Task task = Assert.IsAssignableFrom<Task>(handle.Invoke(handler, [command, TestContext.Current.CancellationToken]));
                    InvalidOperationException captured = await Assert.ThrowsAsync<InvalidOperationException>(async () => await task);
                    Assert.Equal("Captured receipt", captured.Message);
                    BusinessIdempotencyRequest request = Assert.Single(store.Requests);
                    Assert.Equal(("global", "Golden-Key"), (request.Identity.ScopeKey, request.Identity.Key));
                    string legacy = Assert.Single(request.CompatibleFingerprints!);
                    (string operation, string current, string invariant, string persian) = InventoryReceiptVectors.Fingerprints[commandType.Name];
                    Assert.Equal(operation, request.Identity.OperationName);
                    Assert.Equal(current, request.Fingerprint);
                    Assert.Equal(culture.Name.Length == 0 ? invariant : persian, legacy);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static object Construct(Type handler, GoldenStore store, GoldenUnitOfWork transaction)
    {
        ConstructorInfo constructor = Assert.Single(handler.GetConstructors());
        return constructor.Invoke(constructor.GetParameters().Select<ParameterInfo, object?>(parameter => parameter.ParameterType switch
        {
            Type t when t == typeof(IBusinessIdempotency<InventoryWriteModule>) =>
                new GenericBusinessIdempotency<InventoryWriteModule>(store, new InventoryIdempotencyPolicy(), new GoldenClock()),
            Type t when t == typeof(IUnitOfWork) => transaction,
            Type t when t == typeof(StockTransferWorkflow) => Construct(t, store, transaction),
            _ => null
        }).ToArray());
    }

    private sealed class GoldenClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class GoldenStore : IBusinessIdempotencyStore<InventoryWriteModule>
    {
        public List<BusinessIdempotencyRequest> Requests { get; } = [];

        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            Capture(request);

        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            Capture(request);

        private Task<BusinessIdempotencyResult> Capture(BusinessIdempotencyRequest request)
        {
            Requests.Add(request);
            return Task.FromException<BusinessIdempotencyResult>(new InvalidOperationException("Captured receipt"));
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new NotSupportedException();
    }

    private sealed class GoldenUnitOfWork : IUnitOfWork
    {
        public Task<Result<T>> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<Result<T>>> action, Error concurrencyError,
            Error conflictError, CancellationToken cancellationToken = default) => action(cancellationToken);

        public Task<Result> ExecuteSerializableAsync(Func<CancellationToken, Task<Result>> action, Error concurrencyError,
            Error conflictError, CancellationToken cancellationToken = default) => action(cancellationToken);

        public Task<Result> ExecuteSerializableWithRecoveryAsync(Func<CancellationToken, Task<Result>> action,
            Func<Error, CancellationToken, Task<Result>> recover, Error concurrencyError, Error conflictError,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
