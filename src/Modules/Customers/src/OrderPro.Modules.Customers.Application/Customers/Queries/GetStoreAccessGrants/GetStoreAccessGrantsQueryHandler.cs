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
                c.Id AS CustomerId,
                c.Name AS CustomerName,
                g.Id AS GrantId,
                s.Id AS StoreId,
                s.Name AS StoreName
            FROM [customers].Customers AS c
            INNER JOIN (
                SELECT UserId, CustomerId
                FROM [customers].CustomerMemberships
                WHERE UserId = @UserId
                UNION
                SELECT UserId, CustomerId
                FROM [customers].StoreAccessGrants
                WHERE UserId = @UserId
            ) AS access ON access.CustomerId = c.Id
            LEFT JOIN [customers].StoreAccessGrants AS g
                ON g.UserId = @UserId AND g.CustomerId = c.Id
            LEFT JOIN [customers].Stores AS s ON s.Id = g.StoreId
            WHERE c.IsDeleted = 0
            ORDER BY c.Name, c.Id, s.Name, g.Id;
            """;

        List<StoreAccessGrantRow> rows = (await connection.QueryAsync<StoreAccessGrantRow>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken)))
            .AsList();

        IReadOnlyList<StoreAccessGrantCustomerResponse> items = rows
            .GroupBy(x => x.CustomerId)
            .Select(group =>
            {
                StoreAccessGrantRow customer = group.First();
                StoreAccessGrantStoreResponse[] stores = group
                    .Where(x => x.GrantId != Guid.Empty && x.StoreId != Guid.Empty)
                    .Select(x => new StoreAccessGrantStoreResponse(x.GrantId, x.StoreName))
                    .ToArray();

                return new StoreAccessGrantCustomerResponse(
                    customer.CustomerId,
                    customer.CustomerId,
                    customer.CustomerName,
                    stores);
            })
            .ToArray();

        return Result.Success(items);
    }

    private sealed record StoreAccessGrantRow(
        Guid CustomerId,
        string CustomerName,
        Guid GrantId,
        Guid StoreId,
        string StoreName);
}
