using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

internal sealed class ListVisitsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListVisitsQuery, IReadOnlyList<ListedVisit>>
{
    public async Task<Result<IReadOnlyList<ListedVisit>>> Handle(ListVisitsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<VisitSlot> rows = await store.ListVisitsAsync(cancellationToken);
        return rows.Select(item => new ListedVisit(
            item.Id,
            item.VisitorUserId,
            item.CustomerId,
            item.StartsAtUtc,
            item.EndsAtUtc,
            item.Status.ToString(),
            item.DraftLinesJson,
            item.OutreachJson)).ToArray();
    }
}
