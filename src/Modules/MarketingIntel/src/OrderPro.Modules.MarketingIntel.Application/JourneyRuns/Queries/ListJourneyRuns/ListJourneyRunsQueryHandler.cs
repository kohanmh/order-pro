using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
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
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.Id,
                r.JourneyId,
                j.Name AS JourneyName,
                r.UserId,
                r.CustomerId,
                r.Status,
                r.Step,
                r.WaitUntilUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.JourneyId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(j.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Step) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND r.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                  )
            ORDER BY r.UpdatedAtUtc DESC, r.Id DESC;
            """;

        List<JourneyRunRow> rows = (await connection.QueryAsync<JourneyRunRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    HasUserMatch = hasUserMatch ? 1 : 0,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record JourneyRunRow(
        Guid Id,
        Guid JourneyId,
        string? JourneyName,
        Guid UserId,
        Guid? CustomerId,
        string Status,
        string Step,
        DateTime? WaitUntilUtc);
}
