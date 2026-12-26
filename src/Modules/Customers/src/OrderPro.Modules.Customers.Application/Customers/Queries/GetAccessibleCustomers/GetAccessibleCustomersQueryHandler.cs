using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

internal sealed class GetAccessibleCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAccessibleCustomersQuery, IReadOnlyList<AccessibleCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleCustomerResponse>>> Handle(
        GetAccessibleCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                c.[Id] AS {nameof(AccessibleCustomerResponse.Id)},
                c.[Name] AS {nameof(AccessibleCustomerResponse.Name)},
                c.[Code] AS {nameof(AccessibleCustomerResponse.Code)}
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND EXISTS (
                    SELECT 1
                    FROM [customers].CustomerMemberships AS m
                    WHERE m.[CustomerId] = c.[Id] AND m.[UserId] = @UserId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY c.[Name];
            """;

        List<AccessibleCustomerResponse> items =
            (await connection.QueryAsync<AccessibleCustomerResponse>(
                new CommandDefinition(sql, new { request.UserId, Search = search }, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}
