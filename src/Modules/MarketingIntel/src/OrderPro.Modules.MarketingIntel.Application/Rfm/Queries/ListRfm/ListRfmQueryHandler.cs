using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries;
using OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;

internal sealed class ListRfmQueryHandler(
    IRfmQueryRepository queries,
    IHostDirectory host,
    ICustomerDirectoryApi customers) : IQueryHandler<ListRfmQuery, IReadOnlyList<ListedRfm>>
{
    public async Task<Result<IReadOnlyList<ListedRfm>>> Handle(
        ListRfmQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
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

        IReadOnlyList<ListRfmRow> rows = await queries.ListRfmAsync(search, hasCustomerMatch, matchedCustomerIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Select(row => row.CustomerId).Where(id => id != Guid.Empty).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedRfm(
            row.Id,
            Named(row.CustomerId, customerNames),
            row.Frequency,
            row.Monetary,
            row.RScore,
            row.FScore,
            row.MScore,
            row.SegmentLabel,
            row.ComputedAtUtc)).ToArray();
    }

    internal static RfmNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static RfmNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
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
