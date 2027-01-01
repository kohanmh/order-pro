using OrderPro.Modules.MarketingIntel.Application.Events.Queries;
using OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;

internal sealed class ListEventsQueryHandler(
    IEventsQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers) : IQueryHandler<ListEventsQuery, IReadOnlyList<ListedEvent>>
{
    public async Task<Result<IReadOnlyList<ListedEvent>>> Handle(
        ListEventsQuery request,
        CancellationToken cancellationToken)
    {
        int take = request.Take < 1 ? 50 : Math.Min(request.Take, 200);
        string? eventType = string.IsNullOrWhiteSpace(request.EventType) ? null : request.EventType.Trim();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        string[] matchedTypes = [];
        string[] matchedSources = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customers.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(usersTask, customersTask, storesTask);
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
            matchedTypes = CustomerEventLabels.TypesMatching(search);
            matchedSources = CustomerEventLabels.SourcesMatching(search);
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;
        bool hasTypeMatch = matchedTypes.Length > 0;
        bool hasSourceMatch = matchedSources.Length > 0;

        IReadOnlyList<ListEventsRow> rows = await queries.ListEventsAsync(search, eventType, take, hasUserMatch, hasCustomerMatch, hasStoreMatch, hasTypeMatch, hasSourceMatch, matchedUserIds, matchedCustomerIds, matchedStoreIds, matchedTypes, matchedSources, cancellationToken);

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Select(row => row.UserId).Where(id => id is Guid value && value != Guid.Empty).Select(id => id!.Value).Distinct()],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid id && id != Guid.Empty).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames = await LoadStoreNamesAsync(
            host,
            [.. rows.Where(row => row.StoreId is Guid id && id != Guid.Empty).Select(row => row.StoreId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedEvent(
            row.Id,
            CustomerEventLabels.TypeToPersian(row.Name),
            NamedOrNull(row.UserId, userNames),
            NamedOrNull(row.CustomerId, customerNames),
            NamedOrNull(row.StoreId, storeNames),
            CustomerEventLabels.SourceToPersian(row.Source),
            row.OccurredAtUtc)).ToArray();
    }

    internal static EventNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static EventNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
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

    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadStoreNamesAsync(
        IHostDirectory host,
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = [];
        foreach (Guid storeId in storeIds)
        {
            HostStoreResponse? store = await host.GetStoreAsync(storeId, cancellationToken);
            names[storeId] = store?.Name ?? string.Empty;
        }

        return names;
    }
}
