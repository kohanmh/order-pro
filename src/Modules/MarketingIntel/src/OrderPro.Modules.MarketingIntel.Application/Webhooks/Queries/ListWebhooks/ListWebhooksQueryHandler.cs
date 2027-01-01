using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

internal sealed class ListWebhooksQueryHandler(IWebhooksQueryRepository queries)
    : IQueryHandler<ListWebhooksQuery, IReadOnlyList<ListedWebhook>>
{
    public async Task<Result<IReadOnlyList<ListedWebhook>>> Handle(ListWebhooksQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        IReadOnlyList<ListedWebhook> rows = await queries.ListWebhooksAsync(search, cancellationToken);
        return Result.Success(rows);
    }
}
