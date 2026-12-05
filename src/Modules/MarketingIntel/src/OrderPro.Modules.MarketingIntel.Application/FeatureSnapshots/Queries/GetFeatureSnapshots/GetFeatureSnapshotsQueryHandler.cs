using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

internal sealed class GetFeatureSnapshotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IHostDirectory host) : IQueryHandler<GetFeatureSnapshotsQuery, PaginatedResult<FeatureSnapshotItemResponse>>
{
    public async Task<Result<PaginatedResult<FeatureSnapshotItemResponse>>> Handle(
        GetFeatureSnapshotsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql = "FROM [marketingintel].[FeatureSnapshots] AS s";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.Version,
                s.SnapshotAtUtc
            {fromSql}
            ORDER BY s.SnapshotAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<SnapshotRow> rows = (await connection.QueryAsync<SnapshotRow>(
            new CommandDefinition(
                dataSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record SnapshotRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string Version,
        DateTime SnapshotAtUtc);
}
