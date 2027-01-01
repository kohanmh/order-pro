using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;

internal sealed class ListJourneyRunsQueryHandler(
    IJourneyRunsQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers) : IQueryHandler<ListJourneyRunsQuery, IReadOnlyList<ListedJourneyRun>>
{
    public async Task<Result<IReadOnlyList<ListedJourneyRun>>> Handle(
        ListJourneyRunsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            await Task.WhenAll(usersTask, customersTask);
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        IReadOnlyList<ListJourneyRunsRow> rows = await queries.ListJourneyRunsAsync(search, hasUserMatch, hasCustomerMatch, matchedUserIds, matchedCustomerIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Select(row => row.UserId).Where(id => id != Guid.Empty).Distinct()],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedJourneyRun(
            row.Id,
            Named(row.UserId, userNames),
            new JourneyRunNamedRef(row.JourneyId, row.JourneyName ?? string.Empty),
            NamedOrNull(row.CustomerId, customerNames),
            row.Status,
            row.Step,
            row.WaitUntilUtc)).ToArray();
    }

    internal static JourneyRunNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static JourneyRunNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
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
