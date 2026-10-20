using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListOffersQuery(int Page, int PageSize) : IQuery<PaginatedResult<ListedOffer>>;
