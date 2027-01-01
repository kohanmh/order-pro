using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Deliveries.Commands;

internal sealed class ApplyDeliveryCallbackCommandHandler(
    IChannelDeliveryLogCommandRepository channelDeliveryLogCommands,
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

        ChannelDeliveryLog? log = await channelDeliveryLogCommands.GetDeliveryByExternalIdAsync(request.ExternalId.Trim(), cancellationToken);
        if (log is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        log.ApplyCallback(request.Status, request.Provider, request.ExternalId, request.ErrorCode, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
