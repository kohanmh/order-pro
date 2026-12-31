using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal sealed record IdempotencyDecision(bool ShouldReplay, Guid ResourceId, Error? Error, IdempotencyExecution<OrderingWriteModule, Result<Guid>>? Definition = null)
{
    public static IdempotencyDecision Proceed() => new(false, Guid.Empty, null);

    public static IdempotencyDecision Replay(Guid resourceId) => new(true, resourceId, null);

    public static IdempotencyDecision Fail(Error error) => new(false, Guid.Empty, error);
}
