using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.ListBriefings;

internal sealed class ListBriefingsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListBriefingsQuery, IReadOnlyList<ListedBriefing>>
{
    public async Task<Result<IReadOnlyList<ListedBriefing>>> Handle(ListBriefingsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<DailySalesBriefing> rows = await store.ListBriefingsAsync(cancellationToken);
        return rows.Select(item => new ListedBriefing(item.Id, item.VisitorUserId, item.BriefingDate, item.IsPublished)).ToArray();
    }
}
