using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Additional keys must be freshly reserved; a prior replay is a conflict for a consumable secondary key.
public interface IIdempotencyReservationScope
{
    Task<Result> ReserveAdditionalAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);
    Task<Result> ReserveAdditionalAsync(BusinessIdempotencyRequest request, IdempotencySecondaryCompletion completion, CancellationToken cancellationToken);
}
