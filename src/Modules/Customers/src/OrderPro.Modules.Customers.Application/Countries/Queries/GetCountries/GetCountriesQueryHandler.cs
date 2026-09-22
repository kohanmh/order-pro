using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Countries.Queries.GetCountries;

internal sealed class GetCountriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCountriesQuery, PaginatedResult<CountryResponse>>
{
    public async Task<Result<PaginatedResult<CountryResponse>>> Handle(
        GetCountriesQuery request,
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
            FROM [customers].Countries AS c
            WHERE (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
            )
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                c.[Code],
                c.[IsActive]
            {baseSql}
            ORDER BY c.[Name] ASC, c.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<CountryResponse> items = (await connection.QueryAsync<CountryResponse>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<CountryResponse>(items, page, pageSize, totalCount);
    }
}
