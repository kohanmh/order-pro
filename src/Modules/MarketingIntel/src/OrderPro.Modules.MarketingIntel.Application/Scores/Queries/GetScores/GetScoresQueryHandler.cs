using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;

internal sealed class GetScoresQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IHostDirectory host,
    ICustomerDirectoryApi customers) : IQueryHandler<GetScoresQuery, PaginatedResult<ListedScoreRow>>
{
    public async Task<Result<PaginatedResult<ListedScoreRow>>> Handle(
        GetScoresQuery request,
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
            FROM [marketingintel].[CustomerScores] AS s
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(s.ScoreName) LIKE N'%' + LOWER(@Search) + N'%'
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
                s.ScoreName,
                s.Value,
                s.ComputedAtUtc
            {fromSql}
            ORDER BY s.ComputedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ScoreRow> rows = (await connection.QueryAsync<ScoreRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid id && id != Guid.Empty).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        List<ListedScoreRow> items =
        [
            .. rows.Select(row => new ListedScoreRow(
                row.Id,
                row.UserId,
                NamedOrNull(row.CustomerId, customerNames),
                row.ScoreName,
                row.Value,
                row.ComputedAtUtc))
        ];

        return new PaginatedResult<ListedScoreRow>(items, page, pageSize, totalCount);
    }

    internal static ScoreNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static ScoreNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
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

    private sealed record ScoreRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string ScoreName,
        decimal Value,
        DateTime ComputedAtUtc);
}
