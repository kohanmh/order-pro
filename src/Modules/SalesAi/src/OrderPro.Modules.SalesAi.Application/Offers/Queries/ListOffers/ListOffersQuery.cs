using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListOffersQuery : IQuery<IReadOnlyList<ListedOffer>>;
