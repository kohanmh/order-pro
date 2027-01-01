using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

internal sealed class GetVisitorProfilesQueryHandler(
    IVisitorQueryRepository queries,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity,
    IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetVisitorProfilesQuery, PaginatedResult<VisitorProfileListItemResponse>>
{
    public async Task<Result<PaginatedResult<VisitorProfileListItemResponse>>> Handle(
        GetVisitorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        IReadOnlyList<Guid> matchingBranchIds = search is null
            ? []
            : await pricing.SearchVendorBranchIdsAsync(search, cancellationToken);

        (int totalCount, List<VisitorListRow> rows) = await queries.GetVisitorProfilesAsync(page, pageSize, search, hasUserMatch, matchedUserIds, matchingBranchIds, request.VendorBranchId, request.IsActive, cancellationToken);

        if (rows.Count == 0)
        {
            return new PaginatedResult<VisitorProfileListItemResponse>([], page, pageSize, totalCount);
        }

        Guid[] userIds = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        var branches =
            (await pricing.LookupVendorBranchesAsync(
                rows.Where(row => row.VendorBranchId.HasValue)
                    .Select(row => row.VendorBranchId!.Value)
                    .Distinct()
                    .ToArray(),
                cancellationToken)).ToDictionary(item => item.Id);

        List<VisitorProfileListItemResponse> items =
        [
            .. rows.Select(row =>
                Map(
                    row,
                    userNames,
                    row.VendorBranchId is Guid branchId && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
                        ? branch
                        : null))
        ];
        return new PaginatedResult<VisitorProfileListItemResponse>(items, page, pageSize, totalCount);
    }

    private static VisitorProfileListItemResponse Map(
        VisitorListRow row,
        IReadOnlyDictionary<Guid, string> userNames,
        PricingVendorBranchLookup? vendorBranch)
    {
        userNames.TryGetValue(row.UserId, out string? userName);

        return new VisitorProfileListItemResponse(
            row.Id,
            new VisitorNamedRef(row.UserId, userName ?? string.Empty),
            row.Code,
            row.SupervisorId is Guid supervisorId
                ? new VisitorNamedRef(supervisorId, row.SupervisorName ?? string.Empty)
                : null,
            row.SalesLineId is Guid salesLineId
                ? new VisitorNamedRef(salesLineId, row.SalesLineName ?? string.Empty)
                : null,
            row.VendorBranchId,
            vendorBranch?.Name,
            vendorBranch?.Code,
            row.OutSourceId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));
    }


}
