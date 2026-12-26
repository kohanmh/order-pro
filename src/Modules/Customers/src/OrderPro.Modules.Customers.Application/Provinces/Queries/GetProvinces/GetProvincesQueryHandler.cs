using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

internal sealed class GetProvincesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProvincesQuery, PaginatedResult<ProvinceResponse>>
{
    public async Task<Result<PaginatedResult<ProvinceResponse>>> Handle(
        GetProvincesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
                OR CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'
                OR LOWER(ISNULL(c.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'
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
