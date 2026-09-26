using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

internal sealed class GetAllStoreCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllStoreCategoriesQuery, IReadOnlyList<StoreCategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<StoreCategoryLookupResponse>>> Handle(
        GetAllStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                sc.[Id],
                sc.[Name]
            FROM [customers].StoreCategories AS sc
            ORDER BY sc.[Name] ASC, sc.[Id] ASC;
            """;

        List<StoreCategoryLookupResponse> items = (await connection.QueryAsync<StoreCategoryLookupResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
