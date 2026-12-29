using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;

public sealed record GetAdminSegmentMembershipsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<AdminSegmentMembershipItemResponse>>;
