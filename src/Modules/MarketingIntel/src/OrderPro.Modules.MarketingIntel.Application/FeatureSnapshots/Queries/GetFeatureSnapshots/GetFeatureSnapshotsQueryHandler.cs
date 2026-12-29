using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

internal sealed class GetFeatureSnapshotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[FeatureSnapshots] AS s
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(s.Version) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND s.CustomerId IN @CustomerIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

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
                parameters,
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
