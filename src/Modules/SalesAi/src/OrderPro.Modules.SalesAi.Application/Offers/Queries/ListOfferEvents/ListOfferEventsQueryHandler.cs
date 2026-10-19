using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

internal sealed class ListOfferEventsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListOfferEventsQuery, IReadOnlyList<ListedOfferEvent>>
{
    public async Task<Result<IReadOnlyList<ListedOfferEvent>>> Handle(ListOfferEventsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PersonalizedOfferEvent> rows = await store.ListOfferEventsAsync(cancellationToken);
        return rows.Select(item => new ListedOfferEvent(item.Id, item.OfferId, item.Kind.ToString(), item.OccurredAtUtc)).ToArray();
    }
}
