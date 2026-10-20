using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

internal sealed class GetFeatureSnapshotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IHostDirectory host) : IQueryHandler<GetFeatureSnapshotsQuery, IReadOnlyList<FeatureSnapshotItemResponse>>
{
    public async Task<Result<IReadOnlyList<FeatureSnapshotItemResponse>>> Handle(
        GetFeatureSnapshotsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (200)
                s.Id,
                s.UserId,
                s.CustomerId,
                s.Version,
                s.SnapshotAtUtc
            FROM [marketingintel].[FeatureSnapshots] AS s
            ORDER BY s.SnapshotAtUtc DESC, s.Id DESC;
            """;

        List<SnapshotRow> rows = (await connection.QueryAsync<SnapshotRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid id && id != Guid.Empty).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new FeatureSnapshotItemResponse(
            row.Id,
            row.UserId,
            NamedOrNull(row.CustomerId, customerNames),
            row.Version,
            row.SnapshotAtUtc)).ToArray();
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

    private sealed record SnapshotRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string Version,
        DateTime SnapshotAtUtc);
}
