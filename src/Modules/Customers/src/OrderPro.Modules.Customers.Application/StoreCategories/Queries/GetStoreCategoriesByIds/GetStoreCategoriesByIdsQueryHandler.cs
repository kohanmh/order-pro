using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;

internal sealed class GetStoreCategoriesByIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreCategoriesByIdsQuery, IReadOnlyList<CategoryNameResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryNameResponse>>> Handle(
        GetStoreCategoriesByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CategoryNameResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT sc.Id, sc.Name
            FROM [customers].StoreCategories AS sc
            WHERE sc.Id IN @Ids;
            """;

        List<CategoryNameResponse> rows = (await connection.QueryAsync<CategoryNameResponse>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken)))
            .AsList();
        return rows;
    }
}
