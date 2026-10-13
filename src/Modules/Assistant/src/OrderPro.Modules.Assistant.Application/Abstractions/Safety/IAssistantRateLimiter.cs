using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Safety;

public interface IAssistantRateLimiter
{
    Task<Result> ReserveTurnAsync(Guid userId, Guid customerId, CancellationToken cancellationToken);

    Task<Result> ReserveProviderAsync(CancellationToken cancellationToken);
}
