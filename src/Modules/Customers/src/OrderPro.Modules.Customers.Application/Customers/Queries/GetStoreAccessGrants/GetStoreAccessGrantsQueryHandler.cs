using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

internal sealed class GetStoreAccessGrantsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreAccessGrantsQuery, StoreAccessGrantsResponse>
{
    public async Task<Result<StoreAccessGrantsResponse>> Handle(
        GetStoreAccessGrantsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                m.Id AS MembershipId,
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
            LEFT JOIN [customers].CustomerMemberships AS m
                ON m.UserId = @UserId AND m.CustomerId = c.Id
            LEFT JOIN [customers].StoreAccessGrants AS g
                ON g.UserId = @UserId AND g.CustomerId = c.Id
            LEFT JOIN [customers].Stores AS s ON s.Id = g.StoreId
            WHERE c.IsDeleted = 0
            ORDER BY c.Name, c.Id, s.Name, g.Id;
            """;

        List<StoreAccessGrantRow> rows = (await connection.QueryAsync<StoreAccessGrantRow>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken)))
            .AsList();

        StoreAccessGrantCustomerResponse[] customers = rows
            .GroupBy(x => x.CustomerId)
            .Select(group =>
            {
                StoreAccessGrantRow customer = group.First();
                Guid? membershipId = customer.MembershipId is Guid id && id != Guid.Empty ? id : null;
                return new StoreAccessGrantCustomerResponse(
                    membershipId,
                    customer.CustomerId,
                    customer.CustomerName);
            })
            .ToArray();

        StoreAccessGrantStoreResponse[] stores = rows
            .Where(x => x.GrantId != Guid.Empty && x.StoreId != Guid.Empty)
            .DistinctBy(x => x.GrantId)
            .Select(x => new StoreAccessGrantStoreResponse(x.GrantId, x.StoreId, x.StoreName))
            .ToArray();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return new StoreAccessGrantsResponse(customers, stores);
        }

        customers = [.. customers.Where(item =>
            item.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || (item.Id?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            || item.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase))];
        stores = [.. stores.Where(item =>
            item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.StoreId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.StoreName.Contains(term, StringComparison.OrdinalIgnoreCase))];
        return new StoreAccessGrantsResponse(customers, stores);
    }

    private sealed record StoreAccessGrantRow(
        Guid? MembershipId,
        Guid CustomerId,
        string CustomerName,
        Guid GrantId,
        Guid StoreId,
        string StoreName);
}
