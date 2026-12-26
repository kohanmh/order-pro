using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

internal sealed class GetAllTaxRatesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllTaxRatesQuery, IReadOnlyList<TaxRateResponse>>
{
    public async Task<Result<IReadOnlyList<TaxRateResponse>>> Handle(
        GetAllTaxRatesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        List<TaxRateResponse> items = (await connection.QueryAsync<TaxRateResponse>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();

        return Result.Success<IReadOnlyList<TaxRateResponse>>(items);
    }
}