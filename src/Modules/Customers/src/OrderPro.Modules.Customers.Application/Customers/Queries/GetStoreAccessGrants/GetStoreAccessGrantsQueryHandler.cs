using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

internal sealed class GetStoreAccessGrantsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreAccessGrantsQuery, IReadOnlyList<StoreAccessGrantCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<StoreAccessGrantCustomerResponse>>> Handle(
        GetStoreAccessGrantsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                g.Id,
                g.CustomerId,
                c.Name AS CustomerName,
                s.Name AS StoreName
            FROM [customers].StoreAccessGrants AS g
            INNER JOIN [customers].Customers AS c ON c.Id = g.CustomerId
            INNER JOIN [customers].Stores AS s ON s.Id = g.StoreId
            WHERE g.UserId = @UserId
            ORDER BY c.Name, c.Id, s.Name, g.Id;
            """;

        List<StoreAccessGrantRow> rows =
            (await connection.QueryAsync<StoreAccessGrantRow>(sql, new { request.UserId })).AsList();

        IReadOnlyList<StoreAccessGrantCustomerResponse> items = rows
            .GroupBy(x => x.CustomerId)
            .Select(group =>
            {
                StoreAccessGrantRow customer = group.First();
                return new StoreAccessGrantCustomerResponse(
                    customer.CustomerId,
                    customer.CustomerId,
                    customer.CustomerName,
                    group.Select(x => new StoreAccessGrantStoreResponse(x.Id, x.StoreName)).ToArray());
            })
            .ToArray();

        return Result.Success(items);
    }

    private sealed record StoreAccessGrantRow(Guid Id, Guid CustomerId, string CustomerName, string StoreName);
}
