using OrderPro.Modules.MarketingIntel.Domain.Webhooks;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.SetWebhookActive;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands;

internal sealed class SetWebhookActiveCommandHandler(IOutboundWebhookCommandRepository outboundWebhookCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<SetWebhookActiveCommand>
{
    public async Task<Result> Handle(SetWebhookActiveCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await outboundWebhookCommands.GetByIdAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (webhook.IsActive != request.IsActive)
        {
            webhook.Toggle();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
