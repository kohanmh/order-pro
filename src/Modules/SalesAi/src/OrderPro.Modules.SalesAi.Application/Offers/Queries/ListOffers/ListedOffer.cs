namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListedOffer(Guid Id, Guid CustomerId, Guid ProductId, decimal Amount, string Status, string ApprovalStatus);
