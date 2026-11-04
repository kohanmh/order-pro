using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.CreateOutboundWebhooks;

internal sealed class CreateOutboundWebhookCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CreateOutboundWebhookCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        Result<OutboundWebhook> created = OutboundWebhook.Create(
            request.Name,
            request.Destination,
            request.Secret,
            request.EventsJson,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddWebhook(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
