using OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

internal sealed class ListOperationalCampaignAssignmentsQueryHandler(
    ICampaignAssignmentsQueryRepository queries,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<ListOperationalCampaignAssignmentsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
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

        IReadOnlyList<ListOperationalCampaignAssignmentsRow> rows = await queries.ListOperationalCampaignAssignmentsAsync(search, hasUserMatch, hasCustomerMatch, matchedUserIds, matchedCustomerIds, cancellationToken);

        return rows
            .Select(item => new OperationalRecord(item.Id, "campaign-assignments", item.UserId.ToString("D"), item.CreatedAtUtc))
            .ToArray();
    }
}
