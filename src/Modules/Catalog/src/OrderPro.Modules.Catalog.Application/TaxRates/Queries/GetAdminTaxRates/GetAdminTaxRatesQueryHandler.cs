using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

internal sealed class GetAdminTaxRatesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminTaxRatesQuery, PaginatedResult<TaxRateAdminResponse>>
{
    public async Task<Result<PaginatedResult<TaxRateAdminResponse>>> Handle(
        GetAdminTaxRatesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [catalog].TaxRates AS t
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR t.Name LIKE '%' + @Search + '%'
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                t.[Id],
                t.[Name],
                t.[Percent],
                t.[IsDefault],
                t.[IsActive],
                t.[RowVersion]
            {baseSql}
            ORDER BY t.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<TaxRateRow> rows = (await connection.QueryAsync<TaxRateRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        var items = rows.Select(x => new TaxRateAdminResponse(
            x.Id,
            x.Name,
            x.Percent,
            x.IsDefault,
            x.IsActive,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PaginatedResult<TaxRateAdminResponse>(items, page, pageSize, totalCount);
    }

    private sealed record TaxRateRow(
        Guid Id,
        string Name,
        decimal Percent,
        bool IsDefault,
        bool IsActive,
        byte[] RowVersion);
}
