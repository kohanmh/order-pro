using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

internal sealed class GetFeatureSnapshotsQueryHandler(
    IFeatureSnapshotsQueryRepository queries,
    IHostDirectory host,
    ICustomerDirectoryApi customers) : IQueryHandler<GetFeatureSnapshotsQuery, PaginatedResult<FeatureSnapshotItemResponse>>
{
    public async Task<Result<PaginatedResult<FeatureSnapshotItemResponse>>> Handle(
        GetFeatureSnapshotsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        (int totalCount, IReadOnlyList<GetFeatureSnapshotsRow> rows) = await queries.GetFeatureSnapshotsAsync(search, page, pageSize, hasCustomerMatch, matchedCustomerIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid id && id != Guid.Empty).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        List<FeatureSnapshotItemResponse> items =
        [
            .. rows.Select(row => new FeatureSnapshotItemResponse(
                row.Id,
                row.UserId,
                NamedOrNull(row.CustomerId, customerNames),
                row.Version,
                row.SnapshotAtUtc))
        ];

        return new PaginatedResult<FeatureSnapshotItemResponse>(items, page, pageSize, totalCount);
    }

    internal static FeatureSnapshotNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static FeatureSnapshotNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadCustomerNamesAsync(
        IHostDirectory host,
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = [];
        foreach (Guid customerId in customerIds)
        {
            HostCustomerResponse? customer = await host.GetCustomerAsync(customerId, cancellationToken);
            names[customerId] = customer?.Name ?? string.Empty;
        }

        return names;
    }
}
