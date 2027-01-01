using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListWebhooks;

internal sealed class ListOperationalWebhooksQueryHandler(IWebhooksQueryRepository queries)
    : IQueryHandler<ListOperationalWebhooksQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalWebhooksQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListOperationalWebhooksAsync(cancellationToken));
    }
}
