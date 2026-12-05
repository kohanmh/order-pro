using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;

internal sealed class GetStoreOptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreOptionsQuery, IReadOnlyList<StoreOptionResponse>>
{
    public async Task<Result<IReadOnlyList<StoreOptionResponse>>> Handle(
        GetStoreOptionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT s.Id, s.CustomerId, s.Name, s.Code, s.IsActive
            FROM [customers].Stores AS s
            WHERE s.IsActive = 1
            ORDER BY s.Name;
            """;

        List<StoreOptionResponse> items = (await connection.QueryAsync<StoreOptionResponse>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        return items;
    }
}
