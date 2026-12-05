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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        if (customerCategories.Length > 0)
        {
            const string sql =
                """
                SELECT DISTINCT m.UserId
                FROM [customers].CustomerMemberships AS m
                INNER JOIN [customers].Customers AS c ON c.Id = m.CustomerId
                INNER JOIN [customers].CustomerCategoryMemberships AS cm
                    ON cm.CustomerId = m.CustomerId
                INNER JOIN [customers].CustomerCategories AS cc
                    ON cc.Id = cm.CategoryId
                WHERE cm.CategoryId IN @Ids
                  AND c.IsDeleted = 0
                  AND c.IsActive = 1
                  AND cc.IsActive = 1
                """;
            foreach (Guid userId in await connection.QueryAsync<Guid>(new CommandDefinition(sql, new { Ids = customerCategories }, cancellationToken: cancellationToken)))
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
                INNER JOIN [customers].Customers AS c ON c.Id = g.CustomerId
                INNER JOIN [customers].Stores AS s ON s.Id = g.StoreId
                INNER JOIN [customers].StoreCategoryMemberships AS scm
                    ON scm.StoreId = g.StoreId
                INNER JOIN [customers].StoreCategories AS sc
                    ON sc.Id = scm.CategoryId
                WHERE scm.CategoryId IN @Ids
                  AND c.IsDeleted = 0
                  AND c.IsActive = 1
                  AND s.IsActive = 1
                """;
            foreach (Guid userId in await connection.QueryAsync<Guid>(new CommandDefinition(sql, new { Ids = storeCategories }, cancellationToken: cancellationToken)))
            {
                users.Add(userId);
            }
        }

        return users.ToArray();
    }
}
