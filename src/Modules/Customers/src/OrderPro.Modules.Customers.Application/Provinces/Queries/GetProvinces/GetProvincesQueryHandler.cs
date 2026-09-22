using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

internal sealed class GetProvincesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProvincesQuery, PaginatedResult<ProvinceResponse>>
{
    public async Task<Result<PaginatedResult<ProvinceResponse>>> Handle(
        GetProvincesQuery request,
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
            FROM [customers].Provinces AS p
            LEFT JOIN [customers].Countries AS c ON p.CountryId = c.Id
            WHERE (@CountryId IS NULL OR p.CountryId = @CountryId)
              AND (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(p.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(p.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
              )
            """;

        var filter = new { request.CountryId, Search = term };
        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                p.[Id],
                p.[Name],
                p.[Code],
                c.[Id],
                c.[Name]
            {baseSql}
            ORDER BY p.[Name] ASC, p.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.CountryId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<ProvinceResponse> items = (await connection
            .QueryAsync<ProvinceResponse, CountryResponse, ProvinceResponse>(
                dataSql,
                (province, country) => new ProvinceResponse
                {
                    Id = province.Id,
                    Name = province.Name,
                    Code = province.Code,
                    Country = country
                },
                parameters,
                splitOn: "Id")).AsList();

        return new PaginatedResult<ProvinceResponse>(items, page, pageSize, totalCount);
    }
}
