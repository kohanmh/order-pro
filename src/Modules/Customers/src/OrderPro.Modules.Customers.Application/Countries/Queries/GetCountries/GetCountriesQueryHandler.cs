using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using System.Data.Common;

namespace OrderPro.Modules.Customers.Application.Countries.Queries.GetCountries;

internal sealed class GetCountriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCountriesQuery, IReadOnlyList<CountryResponse>>
{
    public async Task<Result<IReadOnlyList<CountryResponse>>> Handle(GetCountriesQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql = """
            SELECT 
                [Id],
                [Name],
                [Code],
                [IsActive]
            FROM [customers].Countries
            ORDER BY [Name]
            """;

        List<CountryResponse> countries = (await connection.QueryAsync<CountryResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken)
        )).AsList();

        return countries;
    }
}