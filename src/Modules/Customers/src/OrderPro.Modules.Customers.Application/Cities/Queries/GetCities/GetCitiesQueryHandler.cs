using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

internal sealed class GetCitiesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCitiesQuery, PaginatedResult<CityResponse>>
{
    public async Task<Result<PaginatedResult<CityResponse>>> Handle(
        GetCitiesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [customers].Cities AS c
            LEFT JOIN [customers].Provinces AS p ON c.ProvinceId = p.Id
            WHERE (@ProvinceId IS NULL OR c.ProvinceId = @ProvinceId)
              AND (@CountryId IS NULL OR p.CountryId = @CountryId)
              AND (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
              )
            """;

        var filter = new { request.CountryId, request.ProvinceId, Search = term };
        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                p.[Id],
                p.[Name]
            {baseSql}
            ORDER BY c.[Name] ASC, c.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.CountryId,
            request.ProvinceId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<CityResponse> items = (await connection
            .QueryAsync<CityResponse, ProvinceResponse, CityResponse>(
                dataSql,
                (city, province) => new CityResponse
                {
                    Id = city.Id,
                    Name = city.Name,
                    Province = province
                },
                parameters,
                splitOn: "Id")).AsList();

        return new PaginatedResult<CityResponse>(items, page, pageSize, totalCount);
    }
}
