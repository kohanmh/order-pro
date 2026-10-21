using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListContentDrafts;

internal sealed class ListOperationalContentDraftsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalContentDraftsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ContentDraft> rows = await store.ListAllDraftsAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(item.Id, "content", item.Title, item.CreatedAtUtc))
            .ToArray();
    }
}
