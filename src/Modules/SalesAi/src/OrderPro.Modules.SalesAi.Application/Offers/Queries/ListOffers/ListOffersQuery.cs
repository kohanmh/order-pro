using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListOffersQuery(
    int Page,
    int PageSize,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    Guid? UserId = null,
    string SearchTerm = "") : IQuery<PaginatedResult<ListedOffer>>;
