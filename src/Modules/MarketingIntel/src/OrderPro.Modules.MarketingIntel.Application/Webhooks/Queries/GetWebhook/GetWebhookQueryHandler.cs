using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.GetWebhook;

internal sealed class GetWebhookQueryHandler(IWebhooksQueryRepository queries) : IQueryHandler<GetWebhookQuery, ListedWebhook>
{
    public async Task<Result<ListedWebhook>> Handle(GetWebhookQuery request, CancellationToken cancellationToken)
    {
        ListedWebhook? webhook = await queries.GetWebhookAsync(request.Id, cancellationToken);
        return webhook is null ? Result.Failure<ListedWebhook>(MarketingIntelErrors.NotFound) : webhook;
    }
}
