using OrderPro.Modules.MarketingIntel.Application.Segments.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;

internal sealed class GetAdminSegmentsQueryHandler(
    ISegmentsQueryRepository queries,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<GetAdminSegmentsQuery, PaginatedResult<AdminSegmentItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminSegmentItemResponse>>> Handle(
        GetAdminSegmentsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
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

        (int totalCount, IReadOnlyList<GetAdminSegmentsRow> rows) = await queries.GetAdminSegmentsAsync(search, page, pageSize, hasUserMatch, matchedUserIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.OwnerId is Guid).Select(row => row.OwnerId!.Value)],
            cancellationToken);

        List<AdminSegmentItemResponse> items = [.. rows.Select(row => Map(row, names))];
        return new PaginatedResult<AdminSegmentItemResponse>(items, page, pageSize, totalCount);
    }

    private static AdminSegmentItemResponse Map(GetAdminSegmentsRow row, IReadOnlyDictionary<Guid, string> names)
    {
        NamedRef? owner = null;
        if (row.OwnerId is Guid ownerId)
        {
            names.TryGetValue(ownerId, out string? name);
            owner = new NamedRef(ownerId, name ?? string.Empty);
        }

        return new AdminSegmentItemResponse(row.Id, row.Name, owner, row.Version, row.IsActive, row.CreatedAtUtc);
    }
}
