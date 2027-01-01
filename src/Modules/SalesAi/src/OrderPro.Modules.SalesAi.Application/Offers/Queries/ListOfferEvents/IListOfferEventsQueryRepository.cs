namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

public interface IListOfferEventsQueryRepository
{
    Task<List<ListedOfferEvent>> ReadAsync(string? search, CancellationToken cancellationToken);
}
