using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

public sealed record ListConsentsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<ListedConsent>>;
