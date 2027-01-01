using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;

internal sealed class GetAdminSegmentMembershipsQueryHandler(
    ISegmentMembershipsQueryRepository queries,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminSegmentMembershipsQuery, PaginatedResult<AdminSegmentMembershipItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminSegmentMembershipItemResponse>>> Handle(
        GetAdminSegmentMembershipsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        (int totalCount, IReadOnlyList<AdminSegmentMembershipItemResponse> items) = await queries.GetAdminSegmentMembershipsAsync(search, page, pageSize, hasUserMatch, hasCustomerMatch, matchedUserIds, matchedCustomerIds, cancellationToken);

        return new PaginatedResult<AdminSegmentMembershipItemResponse>(items.ToList(), page, pageSize, totalCount);
    }
}
