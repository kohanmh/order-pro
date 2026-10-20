using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

public sealed record GetOfferQuery(Guid Id) : IQuery<OfferResponse>;
