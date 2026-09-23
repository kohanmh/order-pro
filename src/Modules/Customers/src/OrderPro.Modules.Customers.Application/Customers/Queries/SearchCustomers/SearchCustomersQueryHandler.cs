using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

internal sealed class SearchCountriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchCustomersQuery, IReadOnlyList<SearchCustomerResponse>>
{
    private const int MaxLimit = 50;
    private const int DefaultLimit = 20;

    public async Task<Result<IReadOnlyList<SearchCustomerResponse>>> Handle(
        SearchCustomersQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit switch
        {
            < 1 => DefaultLimit,
            > MaxLimit => MaxLimit,
            _ => request.Limit
        };

        string term = (request.Term ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT TOP (@Limit)
                c.[Id],
                c.[Name]
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND (
                    @Search = N''
                    OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY
                CASE WHEN LOWER(c.[Name]) LIKE LOWER(@Search) + N'%' THEN 0 ELSE 1 END,
                c.[Name] ASC,
                c.[Id] ASC;
            """;

        List<SearchCustomerResponse> items = (await connection.QueryAsync<SearchCustomerResponse>(
            new CommandDefinition(sql, new { Search = term, Limit = limit }, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}