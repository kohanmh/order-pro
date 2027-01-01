using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

public interface IListOfferEventsQueryRepository : IQueryRepository
{
    Task<List<ListedOfferEvent>> ReadAsync(string? search, CancellationToken cancellationToken);
}
