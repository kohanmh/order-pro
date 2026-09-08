using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using System.Data.Common;

namespace OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

internal sealed class GetProvincesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProvincesQuery, IReadOnlyList<ProvinceResponse>>
{
    public async Task<Result<IReadOnlyList<ProvinceResponse>>> Handle(GetProvincesQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql = """
            SELECT 
                p.[Id],
                p.[Name],
                p.[Code],
                c.[Id],
                c.[Name]
            FROM [customers].Provinces p
            LEFT JOIN [customers].Countries c ON p.CountryId = c.Id
            ORDER BY p.[Name]
            """;

        List<ProvinceResponse> provinces = (await connection
            .QueryAsync<ProvinceResponse, CountryResponse, ProvinceResponse>(
                sql,
                (province, country) =>
                {
                    return new ProvinceResponse() { Id = province.Id, Name = province.Name, Code = province.Code, Country = country };
                },
                splitOn: "Id"
            )).AsList();

        return provinces;
    }
}