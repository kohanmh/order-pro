using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

namespace OrderPro.Modules.Catalog.Infrastructure.TaxRates;

internal sealed class TaxRateQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : ITaxRateQueryRepository
{
    public async Task<(int TotalCount, List<GetAdminTaxRatesQueryHandler.TaxRateRow> Items)> GetAdminTaxRatesAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].TaxRates AS t
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR t.Name LIKE '%' + @Search + '%'
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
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

        (int totalCount, IReadOnlyList<GetAdminTaxRatesQueryHandler.TaxRateRow> items) = await executor.QueryPageAsync<GetAdminTaxRatesQueryHandler.TaxRateRow>(
            QueryConsistency.Eventual, "catalog.GetAdminTaxRates",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public async Task<GetAdminTaxRateQueryHandler.TaxRateRow?> GetAdminTaxRateAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                t.[Id],
                t.[Name],
                t.[Percent],
                t.[IsDefault],
                t.[IsActive],
                t.[RowVersion]
            FROM [catalog].TaxRates AS t
            WHERE t.[Id] = @Id;
            """;

        GetAdminTaxRateQueryHandler.TaxRateRow? row = await executor.QuerySingleOrDefaultAsync<GetAdminTaxRateQueryHandler.TaxRateRow>(
            QueryConsistency.Eventual, "catalog.GetAdminTaxRate",
            sql, new { Id = id }, cancellationToken);

        return row;
    }

    public async Task<List<TaxRateResponse>> GetAllTaxRatesAsync(string? search, CancellationToken cancellationToken)
    {

        const string sql =
            $"""
            SELECT
                t.[Id]      AS {nameof(TaxRateResponse.Id)},
                t.[Name]    AS {nameof(TaxRateResponse.Name)},
                t.[Percent] AS [{nameof(TaxRateResponse.Percent)}]
            FROM [catalog].[TaxRates] AS t
            WHERE t.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), t.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(t.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(32), t.[Percent]) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY t.[Name] ASC;
            """;

        var items = (await executor.QueryAsync<TaxRateResponse>(
            QueryConsistency.Eventual, "catalog.GetAllTaxRates",
            sql, new { Search = search }, cancellationToken)).ToList();

        return items;
    }
}
