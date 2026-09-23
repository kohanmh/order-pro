using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

internal sealed class SearchVendorsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchVendorsQuery, IReadOnlyList<SearchVendorResponse>>
{
    private const int MaxLimit = 50;
    private const int DefaultLimit = 20;

    public async Task<Result<IReadOnlyList<SearchVendorResponse>>> Handle(
        SearchVendorsQuery request,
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
                v.[Id],
                v.[Name]
            FROM [pricing].Vendors AS v
            WHERE v.[IsActive] = 1
              AND (
                    @Search = N''
                    OR LOWER(v.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(v.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY
                CASE
                    WHEN LOWER(v.[Name]) LIKE LOWER(@Search) + N'%' THEN 0
                    WHEN LOWER(v.[Code]) LIKE LOWER(@Search) + N'%' THEN 0
                    ELSE 1
                END,
                v.[Name] ASC,
                v.[Id] ASC;
            """;

        List<SearchVendorResponse> items = (await connection.QueryAsync<SearchVendorResponse>(
            new CommandDefinition(sql, new { Search = term, Limit = limit }, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
