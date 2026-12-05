using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;

internal sealed class ListEventsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<ListEventsQuery, IReadOnlyList<ListedEvent>>
{
    public async Task<Result<IReadOnlyList<ListedEvent>>> Handle(
        ListEventsQuery request,
        CancellationToken cancellationToken)
    {
        int take = request.Take < 1 ? 50 : Math.Min(request.Take, 200);
        string? eventType = string.IsNullOrWhiteSpace(request.EventType) ? null : request.EventType.Trim();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (@Take)
                e.Id,
                e.Name,
                e.CustomerId,
                e.UserId,
                e.StoreId,
                e.Source,
                e.OccurredAtUtc
            FROM [marketingintel].[CustomerEvents] AS e
            WHERE (@EventType IS NULL OR e.Name = @EventType)
            ORDER BY e.OccurredAtUtc DESC, e.Id DESC;
            """;

        List<EventRow> rows = (await connection.QueryAsync<EventRow>(
            new CommandDefinition(
                sql,
                new { Take = take, EventType = eventType },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record EventRow(
        Guid Id,
        string Name,
        Guid? CustomerId,
        Guid? UserId,
        Guid? StoreId,
        string Source,
        DateTime OccurredAtUtc);
}
