namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

public sealed record ListedOfferEvent(Guid Id, Guid OfferId, string Kind, DateTime OccurredAtUtc);
