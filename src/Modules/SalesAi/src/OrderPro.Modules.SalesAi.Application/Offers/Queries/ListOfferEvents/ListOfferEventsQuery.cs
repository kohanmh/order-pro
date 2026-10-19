using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

public sealed record ListOfferEventsQuery : IQuery<IReadOnlyList<ListedOfferEvent>>;
