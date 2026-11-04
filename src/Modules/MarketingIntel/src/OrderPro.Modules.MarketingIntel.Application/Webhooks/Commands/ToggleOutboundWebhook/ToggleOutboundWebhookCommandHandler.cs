using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.ToggleOutboundWebhook;

internal sealed class ToggleOutboundWebhookCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleOutboundWebhookCommand>
{
    public async Task<Result> Handle(ToggleOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        webhook.Toggle();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
