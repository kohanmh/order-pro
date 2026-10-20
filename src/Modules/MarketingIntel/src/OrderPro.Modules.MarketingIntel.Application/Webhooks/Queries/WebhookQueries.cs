using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;

public sealed record ListedWebhook(Guid Id, string Name, string Destination, bool IsActive);
public sealed record ListWebhooksQuery : IQuery<IReadOnlyList<ListedWebhook>>;

internal sealed class ListWebhooksQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListWebhooksQuery, IReadOnlyList<ListedWebhook>>
{
    public async Task<Result<IReadOnlyList<ListedWebhook>>> Handle(ListWebhooksQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboundWebhook> rows = await store.ListWebhooksAsync(cancellationToken);
        return rows.Select(item => new ListedWebhook(item.Id, item.Name, item.Url, item.IsActive)).ToArray();
    }
}

public sealed record GetWebhookQuery(Guid Id) : IQuery<ListedWebhook>;

internal sealed class GetWebhookQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetWebhookQuery, ListedWebhook>
{
    public async Task<Result<ListedWebhook>> Handle(GetWebhookQuery request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        return webhook is null
            ? Result.Failure<ListedWebhook>(MarketingIntelErrors.NotFound)
            : new ListedWebhook(webhook.Id, webhook.Name, webhook.Url, webhook.IsActive);
    }
}
