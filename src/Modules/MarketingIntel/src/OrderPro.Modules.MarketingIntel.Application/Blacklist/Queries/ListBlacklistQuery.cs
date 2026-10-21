using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public sealed record ListBlacklistQuery(int Page, int PageSize) : IQuery<PaginatedResult<ListedBlacklist>>;
