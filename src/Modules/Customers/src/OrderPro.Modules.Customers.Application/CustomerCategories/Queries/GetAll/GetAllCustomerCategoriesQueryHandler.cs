using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using System.Data.Common;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

internal sealed class GetAllCustomerCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryLookupResponse>>> Handle(
        GetAllCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                Id AS  {nameof(CustomerCategoryLookupResponse.Id)},
                cc.Name AS {nameof(CustomerCategoryLookupResponse.Name)}
            FROM customers.CustomerCategories AS cc
            WHERE (@OnlyActive = 0 OR cc.IsActive = 1)
            ORDER BY cc.Name ASC;
            """;

        var parameters = new { OnlyActive = request.OnlyActive ? 1 : 0 };

        List<CustomerCategoryLookupResponse> items =
            (await connection.QueryAsync<CustomerCategoryLookupResponse>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}