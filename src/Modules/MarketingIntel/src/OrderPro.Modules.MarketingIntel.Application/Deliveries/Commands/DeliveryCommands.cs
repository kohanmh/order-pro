using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Deliveries.Commands;

public sealed record ApplyDeliveryCallbackCommand(
    string ExternalId,
    DeliveryStatus Status,
    string? Provider,
    string? ErrorCode) : ICommand;

internal sealed class ApplyDeliveryCallbackCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ApplyDeliveryCallbackCommand>
{
    public async Task<Result> Handle(ApplyDeliveryCallbackCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalId))
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        ChannelDeliveryLog? log = await store.GetDeliveryByExternalIdAsync(request.ExternalId.Trim(), cancellationToken);
        if (log is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        log.ApplyCallback(request.Status, request.Provider, request.ExternalId, request.ErrorCode, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
