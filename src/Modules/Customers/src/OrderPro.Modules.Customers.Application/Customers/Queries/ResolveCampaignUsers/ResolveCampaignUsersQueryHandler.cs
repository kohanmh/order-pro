using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;

internal sealed class ResolveCampaignUsersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ResolveCampaignUsersQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        ResolveCampaignUsersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerCategories = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategories = IdentifierNormalizer.Normalize(request.StoreCategoryIds);
        var users = new HashSet<Guid>();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        if (customerCategories.Length > 0)
        {
            const string sql =
                """
                SELECT DISTINCT m.UserId
                FROM [customers].CustomerMemberships AS m
                INNER JOIN [customers].CustomerCategoryMemberships AS c
                    ON c.CustomerId = m.CustomerId
                WHERE c.CategoryId IN @Ids
                """;
            foreach (Guid userId in await connection.QueryAsync<Guid>(sql, new { Ids = customerCategories }))
            {
                users.Add(userId);
            }
        }

        if (storeCategories.Length > 0)
        {
            const string sql =
                """
                SELECT DISTINCT g.UserId
                FROM [customers].StoreAccessGrants AS g
                INNER JOIN [customers].StoreCategoryMemberships AS s
                    ON s.StoreId = g.StoreId
                WHERE s.CategoryId IN @Ids
                """;
            foreach (Guid userId in await connection.QueryAsync<Guid>(sql, new { Ids = storeCategories }))
            {
                users.Add(userId);
            }
        }

        return users.ToArray();
    }
}
