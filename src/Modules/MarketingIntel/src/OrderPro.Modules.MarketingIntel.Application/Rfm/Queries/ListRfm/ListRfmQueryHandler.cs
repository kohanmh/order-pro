using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;

internal sealed class ListRfmQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.Id,
                r.CustomerId,
                r.Frequency,
                r.Monetary,
                r.RScore,
                r.FScore,
                r.MScore,
                r.SegmentLabel,
                r.ComputedAtUtc
            FROM [marketingintel].[CustomerRfms] AS r
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(r.SegmentLabel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                  )
            ORDER BY r.ComputedAtUtc DESC, r.Id DESC;
            """;

        List<RfmRow> rows = (await connection.QueryAsync<RfmRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record RfmRow(
        Guid Id,
        Guid CustomerId,
        int Frequency,
        decimal Monetary,
        int RScore,
        int FScore,
        int MScore,
        string SegmentLabel,
        DateTime ComputedAtUtc);
}
