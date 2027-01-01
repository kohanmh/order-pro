using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

internal sealed class ListOfferEventsQueryHandler(IListOfferEventsQueryRepository repository)
    : IQueryHandler<ListOfferEventsQuery, IReadOnlyList<ListedOfferEvent>>
{
    public async Task<Result<IReadOnlyList<ListedOfferEvent>>> Handle(
        ListOfferEventsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        List<ListedOfferEvent> rows = await repository.ReadAsync(search, cancellationToken);
        return rows;
    }
}
