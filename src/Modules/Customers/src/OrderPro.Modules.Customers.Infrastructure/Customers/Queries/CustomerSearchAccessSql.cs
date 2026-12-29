namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal static class CustomerSearchAccessSql
{
    internal const string Membership = """
        EXISTS (SELECT 1 FROM [customers].CustomerMemberships AS m
                WHERE m.CustomerId = c.Id AND m.UserId = @UserId)
        """;

    // A grant list restricts the user's access within its owning customer.
    internal const string StoreGrants = """
        (NOT EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                     WHERE g.CustomerId = c.Id AND g.UserId = @UserId)
         OR EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                    WHERE g.CustomerId = c.Id AND g.UserId = @UserId AND g.StoreId = s.Id))
        """;

    internal const string CustomerVisibility = $"""
        (@CanReadDirectory = 1 OR (
            c.IsActive = 1 AND c.IsDeleted = 0 AND (
                (@DelegatedStoreId IS NULL AND {Membership})
                OR (c.Id = @DelegatedCustomerId AND EXISTS (
                    SELECT 1 FROM [customers].Stores AS s
                    WHERE s.Id = @DelegatedStoreId AND s.CustomerId = c.Id AND s.IsActive = 1
                      AND {StoreGrants}
                ))
            )
        ))
        """;

    internal const string StoreVisibility = $"""
        (@CanReadDirectory = 1 OR (
            s.IsActive = 1 AND c.IsActive = 1 AND c.IsDeleted = 0 AND (
                (@DelegatedStoreId IS NULL AND {Membership})
                OR (c.Id = @DelegatedCustomerId AND s.Id = @DelegatedStoreId)
            )
            AND {StoreGrants}
        ))
        """;
}
