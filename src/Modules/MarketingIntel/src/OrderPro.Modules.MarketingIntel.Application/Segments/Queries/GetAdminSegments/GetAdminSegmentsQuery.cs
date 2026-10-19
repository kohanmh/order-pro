using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;

public sealed record GetAdminSegmentsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<AdminSegmentItemResponse>>;
