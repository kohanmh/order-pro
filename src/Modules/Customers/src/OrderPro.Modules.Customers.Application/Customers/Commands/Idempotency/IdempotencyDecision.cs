using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

internal sealed record IdempotencyDecision(bool ShouldReplay, Guid ResourceId, Error? Error)
{
    public static IdempotencyDecision Proceed() => new(false, Guid.Empty, null);

    public static IdempotencyDecision Replay(Guid resourceId) => new(true, resourceId, null);

    public static IdempotencyDecision Fail(Error error) => new(false, Guid.Empty, error);
}
