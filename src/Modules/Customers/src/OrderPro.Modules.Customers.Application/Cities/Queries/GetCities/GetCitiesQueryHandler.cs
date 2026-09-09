using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

internal sealed class GetCitiesQueryHandler(IDbConnectionFactory dbConnectionFactory) : IQueryHandler<GetCitiesQuery, IReadOnlyList<CityResponse>>
{
    public async Task<Result<IReadOnlyList<CityResponse>>> Handle(GetCitiesQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql = """
            SELECT 
                c.[Id],
                c.[Name],
                p.[Id],
                p.[Name]
            FROM [customers].Cities c
            LEFT JOIN [customers].Provinces p ON c.ProvinceId = p.Id
            ORDER BY c.[Name]
        """;

        List<CityResponse> cities = (await connection
            .QueryAsync<CityResponse, ProvinceResponse, CityResponse>(
                sql,
                (city, province) =>
                {
                    return new CityResponse() { Id = city.Id, Name = city.Name, Province = province };
                },
                splitOn: "Id"
            )).AsList();

        return cities;
    }
}