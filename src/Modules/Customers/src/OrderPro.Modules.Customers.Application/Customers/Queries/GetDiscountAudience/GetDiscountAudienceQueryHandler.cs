using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed class GetDiscountAudienceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDiscountAudienceQuery, DiscountAudienceResponse>
{
    public async Task<Result<DiscountAudienceResponse>> Handle(
        GetDiscountAudienceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        DiscountAudienceResponse? value = await LoadAsync(
            connection, request.UserId, request.CustomerId, request.StoreId, request.Delegated, cancellationToken);
        return value is null
            ? Result.Failure<DiscountAudienceResponse>(CustomerErrors.NotFound(request.CustomerId))
            : value;
    }

    internal static async Task<DiscountAudienceResponse?> LoadAsync(
        DbConnection connection,
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty)
        {
            return null;
        }

        const string customerSql =
            """
            SELECT Id, Name, IsActive, IsDeleted, Phone, [Address], [PostalCode], NationalCode, EconomicCode
            FROM [customers].Customers
            WHERE Id = @CustomerId;
            """;

        CustomerRow? customer = await connection.QuerySingleOrDefaultAsync<CustomerRow>(new CommandDefinition(customerSql, new { CustomerId = customerId }, cancellationToken: cancellationToken));
        if (customer is null || customer.IsDeleted)
        {
            return null;
        }

        const string memberSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].CustomerMemberships
                WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END;
            """;

        bool member = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(memberSql, new { UserId = userId, CustomerId = customerId }, cancellationToken: cancellationToken));

        StoreRow? store = null;
        if (storeId.HasValue)
        {
            const string storeSql =
                """
                SELECT Id, [CustomerId], [Name], [IsActive], [Phone], [Address]
                FROM [customers].Stores
                WHERE Id = @StoreId;
                """;

            store = await connection.QuerySingleOrDefaultAsync<StoreRow>(new CommandDefinition(storeSql, new { StoreId = storeId.Value }, cancellationToken: cancellationToken));

            const string grantSql =
                """
                SELECT
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants
                        WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END AS bit) AS Restricted,
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants
                        WHERE UserId = @UserId AND StoreId = @StoreId) THEN 1 ELSE 0 END AS bit) AS Assigned;
                """;

            GrantRow grants = await connection.QuerySingleAsync<GrantRow>(new CommandDefinition(
                grantSql,
                new { UserId = userId, CustomerId = customerId, StoreId = storeId.Value }, cancellationToken: cancellationToken));

            if (!AssistantScopePolicy.CanAccess(
                    true,
                    customer.IsActive,
                    member || delegated,
                    store?.IsActive == true,
                    store?.CustomerId == customerId,
                    grants.Restricted,
                    grants.Assigned))
            {
                return null;
            }
        }
        else if (!customer.IsActive || !(member || delegated))
        {
            return null;
        }

        const string customerCategoriesSql =
            """
            SELECT CategoryId
            FROM [customers].CustomerCategoryMemberships
            WHERE CustomerId = @CustomerId
            ORDER BY CategoryId;
            """;

        Guid[] customerCategories =
            (await connection.QueryAsync<Guid>(new CommandDefinition(customerCategoriesSql, new { CustomerId = customerId }, cancellationToken: cancellationToken))).ToArray();

        Guid[] storeCategories = [];
        if (storeId.HasValue)
        {
            const string storeCategoriesSql =
                """
                SELECT CategoryId
                FROM [customers].StoreCategoryMemberships
                WHERE StoreId = @StoreId
                ORDER BY CategoryId;
                """;

            storeCategories =
                (await connection.QueryAsync<Guid>(new CommandDefinition(storeCategoriesSql, new { StoreId = storeId.Value }, cancellationToken: cancellationToken))).ToArray();
        }

        string address = (store?.Address ?? customer.Address).Trim();
        string recipient = (store?.Name ?? customer.Name).Trim();
        string phone = (store?.Phone ?? customer.Phone).Trim();

        if (!storeId.HasValue)
        {
            return new DiscountAudienceResponse(
                customerId,
                null,
                customerCategories,
                storeCategories,
                null,
                null,
                address,
                recipient,
                phone,
                customer.Name,
                string.Empty,
                customer.NationalCode,
                customer.EconomicCode,
                customer.Address,
                customer.PostalCode,
                string.Empty);
        }

        const string restrictionSql =
            """
            SELECT Scope, ScopeId, Kind, MethodId
            FROM [customers].StoreMethodRestrictions
            WHERE (Scope = N'Store' AND ScopeId = @StoreId)
               OR (@HasCategories = 1 AND Scope = N'StoreCategory' AND ScopeId IN @StoreCategories);
            """;

        List<RestrictionRow> restrictionRows =
            (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(
                restrictionSql,
                new
                {
                    StoreId = storeId.Value,
                    HasCategories = storeCategories.Length > 0 ? 1 : 0,
                    StoreCategories = storeCategories.Length == 0 ? new[] { Guid.Empty } : storeCategories
                }, cancellationToken: cancellationToken))).AsList();

        var restrictions = restrictionRows
            .Select(x => StoreMethodRestriction.Create(x.Scope, x.ScopeId, x.Kind, x.MethodId))
            .ToList();

        return new DiscountAudienceResponse(
            customerId,
            storeId,
            customerCategories,
            storeCategories,
            StoreMethodPolicy.Resolve(restrictions, storeId.Value, storeCategories, StoreMethodKind.Payment),
            StoreMethodPolicy.Resolve(restrictions, storeId.Value, storeCategories, StoreMethodKind.Delivery),
            address,
            recipient,
            phone,
            customer.Name,
            store?.Name ?? string.Empty,
            customer.NationalCode,
            customer.EconomicCode,
            customer.Address,
            customer.PostalCode,
            store?.Address ?? string.Empty);
    }

    private sealed record CustomerRow(
        Guid Id,
        string Name,
        bool IsActive,
        bool IsDeleted,
        string Phone,
        string Address,
        string PostalCode,
        string NationalCode,
        string EconomicCode);

    private sealed record StoreRow(Guid Id, Guid CustomerId, string Name, bool IsActive, string Phone, string Address);

    internal sealed class GrantRow
    {
        public bool Restricted { get; init; }
        public bool Assigned { get; init; }
    }
    private sealed record RestrictionRow(StoreMethodScope Scope, Guid ScopeId, StoreMethodKind Kind, Guid MethodId);
}
