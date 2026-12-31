using System.Globalization;
using System.Reflection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Testing;

namespace OrderPro.Modules.Pricing.UnitTests;

public sealed class PricingIdempotencyGoldenTests
{
    [Fact]
    public async Task Pricing_handlers_match_pre_migration_fingerprint_vectors()
    {
        CultureInfo priorCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (CultureInfo culture in new[] { CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("fa-IR") })
            {
                CultureInfo.CurrentCulture = culture;
                object[] commands = PricingReceiptVectors.Commands(" Golden-Key ");
                Assert.Equal(PricingReceiptVectors.Fingerprints.Count, commands.Length);
                foreach (object command in commands)
                {
                    var store = new GoldenStore();
                    Type commandType = command.GetType();
                    Type handlerType = commandType.Assembly.GetType(commandType.FullName + "Handler", throwOnError: true)!;
                    ConstructorInfo constructor = Assert.Single(handlerType.GetConstructors());
                    object?[] arguments = constructor.GetParameters().Select<ParameterInfo, object?>(parameter => parameter.ParameterType switch
                    {
                        Type t when t == typeof(IBusinessIdempotency<PricingWriteModule>) =>
                            new GenericBusinessIdempotency<PricingWriteModule>(store, new PricingIdempotencyPolicy(), new GoldenClock()),
                        Type t when t == typeof(IUnitOfWork) => new GoldenUnitOfWork(),
                        _ => null
                    }).ToArray();
                    object handler = constructor.Invoke(arguments);
                    MethodInfo handle = handlerType.GetMethod("Handle")!;
                    Task task = Assert.IsAssignableFrom<Task>(handle.Invoke(handler, [command, TestContext.Current.CancellationToken]));
                    await task;
                    Result result = Assert.IsAssignableFrom<Result>(task.GetType().GetProperty("Result")!.GetValue(task));
                    Assert.True(result.IsSuccess, result.Error.Code);

                    BusinessIdempotencyRequest request = Assert.Single(store.Requests);
                    string previous = Assert.Single(request.CompatibleFingerprints!);
                    Assert.Equal(("pricing-mutation", "global", "Golden-Key"),
                        (request.Identity.OperationName, request.Identity.ScopeKey, request.Identity.Key));
                    (string current, string invariant, string persian) = PricingReceiptVectors.Fingerprints[commandType.Name];
                    Assert.Equal(current, request.Fingerprint);
                    Assert.Equal(culture.Name.Length == 0 ? invariant : persian, previous);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = priorCulture;
        }

    }

    private sealed class GoldenClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class GoldenStore : IBusinessIdempotencyStore<PricingWriteModule>
    {
        public List<BusinessIdempotencyRequest> Requests { get; } = [];

        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, PricingReceiptVectors.ResourceId));
        }

        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new NotSupportedException();
    }

    private sealed class GoldenUnitOfWork : IUnitOfWork
    {
        public Task<Result> ExecuteInTransactionAsync(Func<CancellationToken, Task<Result>> stage,
            Error concurrencyError, Error conflictError, CancellationToken cancellationToken) => stage(cancellationToken);

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
