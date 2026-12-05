using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

internal sealed class GetStoresByCustomerIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoresByCustomerIdsQuery, IReadOnlyList<CustomerStoresResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerStoresResponse>>> Handle(
        GetStoresByCustomerIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerIds = request.CustomerIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(250)
            .ToArray();

        if (customerIds.Length == 0)
        {
            return Array.Empty<CustomerStoresResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT s.CustomerId, s.Id, s.Name
            FROM [customers].Stores AS s
            WHERE s.CustomerId IN @CustomerIds
            ORDER BY s.Name, s.Id;
            """;

        List<StoreRow> rows = (await connection.QueryAsync<StoreRow>(
            new CommandDefinition(sql, new { CustomerIds = customerIds }, cancellationToken: cancellationToken)))
            .AsList();

        Dictionary<Guid, List<CustomerStoreItemResponse>> storesByCustomer = customerIds
            .ToDictionary(id => id, _ => new List<CustomerStoreItemResponse>());

        foreach (StoreRow row in rows)
        {
            if (storesByCustomer.TryGetValue(row.CustomerId, out List<CustomerStoreItemResponse>? stores))
            {
                stores.Add(new CustomerStoreItemResponse(row.Id, row.Name));
            }
        }

        return customerIds
            .Select(id => new CustomerStoresResponse(id, storesByCustomer[id]))
            .ToArray();
    }

    private sealed record StoreRow(Guid CustomerId, Guid Id, string Name);
}
