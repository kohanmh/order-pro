using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

internal sealed class GetAllTaxRatesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllTaxRatesQuery, IReadOnlyList<TaxRateResponse>>
{
    public async Task<Result<IReadOnlyList<TaxRateResponse>>> Handle(
        GetAllTaxRatesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                t.[Id]      AS {nameof(TaxRateResponse.Id)},
                t.[Name]    AS {nameof(TaxRateResponse.Name)},
                t.[Percent] AS [{nameof(TaxRateResponse.Percent)}]
            FROM [catalog].[TaxRates] AS t
            WHERE t.[IsActive] = 1
            ORDER BY t.[Name] ASC;
            """;

        List<TaxRateResponse> items = (await connection.QueryAsync<TaxRateResponse>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        return Result.Success<IReadOnlyList<TaxRateResponse>>(items);
    }
}