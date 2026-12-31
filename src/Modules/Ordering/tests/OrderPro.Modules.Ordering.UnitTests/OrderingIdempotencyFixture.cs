using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.UnitTests;

internal static class OrderingIdempotencyFixture
{
    internal static IBusinessIdempotency<OrderingWriteModule> Create() =>
        new GenericBusinessIdempotency<OrderingWriteModule>(new MemoryStore(), new OrderingIdempotencyPolicy(), new Clock());

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class MemoryStore : IBusinessIdempotencyStore<OrderingWriteModule>
    {
        private readonly Dictionary<IdempotencyIdentity, (string Fingerprint, Guid Resource)> completed = [];
        private sealed record Reservation(BusinessIdempotencyRequest Request) : BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved);

        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!completed.TryGetValue(request.Identity, out (string Fingerprint, Guid Resource) receipt))
            {
                return Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Available));
            }
            bool matches = request.Fingerprint == receipt.Fingerprint || request.CompatibleFingerprints?.Contains(receipt.Fingerprint, StringComparer.Ordinal) == true;
            return Task.FromResult(matches ? new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, receipt.Resource)
                : new BusinessIdempotencyResult(BusinessIdempotencyStatus.Conflict));
        }

        public async Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
            // Tests use synchronous fake transactions; a failed stage must not create a completed receipt.
            return result.Status == BusinessIdempotencyStatus.Available ? new Reservation(request) : result;
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null)
        {
            var owned = (Reservation)reservation;
            completed.Add(owned.Request.Identity, (owned.Request.Fingerprint, resourceId));
        }

        public Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
