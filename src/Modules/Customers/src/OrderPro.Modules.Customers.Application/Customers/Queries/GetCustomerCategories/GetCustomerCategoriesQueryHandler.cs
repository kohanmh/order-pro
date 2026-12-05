using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

internal sealed class GetCustomerCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryResponse>>> Handle(
        GetCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Customers WHERE Id = @CustomerId
            ) THEN 1 ELSE 0 END;
            """;

        int exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(existsSql, new { request.CustomerId }, cancellationToken: cancellationToken));
        if (exists == 0)
        {
            return Result.Failure<IReadOnlyList<CustomerCategoryResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        const string sql =
            """
            SELECT
                cc.[Id],
                cc.[Name],
                cc.[Color]
            FROM [customers].CustomerCategoryMemberships AS m
            INNER JOIN [customers].CustomerCategories AS cc ON cc.Id = m.CategoryId
            WHERE m.CustomerId = @CustomerId AND cc.[IsActive]=1
            ORDER BY cc.[Name] ASC, cc.[Id] ASC;
            """;

        List<CustomerCategoryResponse> items = (await connection.QueryAsync<CustomerCategoryResponse>(
            new CommandDefinition(sql, new { request.CustomerId }, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
