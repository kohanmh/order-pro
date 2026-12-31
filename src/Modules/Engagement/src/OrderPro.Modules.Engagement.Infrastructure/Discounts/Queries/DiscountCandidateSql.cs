using System.Text;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Queries;

/// <summary>
/// Builds the batched candidate-id command. Input JSON is parsed once; each
/// targeting table is grouped once. A discount is dropped only when a
/// restriction exists and none of the scoped ids match.
/// </summary>
internal static class DiscountCandidateSql
{
    internal static string Build(
        bool hasProductScope,
        bool hasCategoryScope,
        bool filterAudienceCategories,
        bool hasVendorScope,
        bool publicAudienceOnly = false,
        bool hasCustomer = false)
    {
        // CTEs preserve grouped targeting semantics without table-variable writes.
        List<string> ctes =
        [
            IdCte("tmpProduct", "@ProductIdsJson"),
            IdCte("tmpCategory", "@CategoryIdsJson"),
            IdCte("tmpCustomerCategory", "@CustomerCategoryIdsJson"),
            IdCte("tmpStoreCategory", "@StoreCategoryIdsJson"),
            IdCte("tmpVendor", "@VendorIdsJson")
        ];
        if (hasProductScope)
        {
            ctes.Add(MatchCte("mProduct", "DiscountProducts", "ProductId", "tmpProduct"));
        }

        if (hasCategoryScope)
        {
            ctes.Add(MatchCte("mCategory", "DiscountCatalogCategories", "CategoryId", "tmpCategory"));
        }

        if (filterAudienceCategories)
        {
            ctes.Add(MatchCte("mCustomerCategory", "DiscountCustomerCategories", "CustomerCategoryId", "tmpCustomerCategory"));
            ctes.Add(MatchCte("mStoreCategory", "DiscountStoreCategories", "StoreCategoryId", "tmpStoreCategory"));
        }

        if (hasVendorScope)
        {
            ctes.Add(MatchCte("mVendor", "DiscountVendors", "VendorId", "tmpVendor"));
        }

        var sql = new StringBuilder("WITH ");
        sql.AppendLine(string.Join(",\n", ctes));

        // Eligibility and restriction flags come back together. EXISTS seeks
        // DiscountCustomers by DiscountId and, for a known customer, by the
        // composite key. The query does not aggregate other customers' rows.
        sql.AppendLine(
            """
            SELECT d.Id AS DiscountId,
                   CAST(CASE WHEN EXISTS (
                       SELECT 1
                       FROM [engagement].[DiscountCustomers] AS dc
                       WHERE dc.DiscountId = d.Id
                   ) THEN 1 ELSE 0 END AS bit) AS HasCustomerRestrictions
            FROM [engagement].Discounts AS d
            WHERE d.IsActive = 1
              AND (@ExcludeRequiresCode = 0 OR d.RequiresCode = 0)
              AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
              AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now)
            """);

        if (hasProductScope)
        {
            // Volume schemes match through tier products. Header DiscountProducts stays
            // the source for Product/Combo targeting, where an empty set still means open.
            sql.AppendLine(
                """
                  AND (
                        (
                            d.Category = N'Volume'
                            AND EXISTS (
                                SELECT 1
                                FROM [engagement].DiscountTiers AS t
                                INNER JOIN [engagement].DiscountTierProducts AS tp
                                    ON tp.DiscountTierId = t.Id
                                INNER JOIN tmpProduct AS rp ON rp.Id = tp.ProductId
                                WHERE t.DiscountId = d.Id
                            )
                        )
                        OR (
                            d.Category <> N'Volume'
                            AND NOT EXISTS (SELECT 1 FROM mProduct AS m WHERE m.Id = d.Id AND m.Hit = 0)
                        )
                  )
                """);
        }

        if (hasCategoryScope)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM mCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                """);
        }

        if (filterAudienceCategories)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM mCustomerCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                  AND NOT EXISTS (SELECT 1 FROM mStoreCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                """);
        }

        if (hasVendorScope)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM mVendor AS m WHERE m.Id = d.Id AND m.Hit = 0)
                """);
        }

        if (publicAudienceOnly || !hasCustomer)
        {
            // No customer, or a public-only path: a scheme with any customer-list
            // row is not eligible. Guid.Empty is never treated as a member.
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM [engagement].[DiscountCustomers] AS dc WHERE dc.DiscountId = d.Id)
                """);
        }
        else
        {
            sql.AppendLine(
                """
                  AND (
                        NOT EXISTS (
                            SELECT 1
                            FROM [engagement].[DiscountCustomers] AS dc
                            WHERE dc.DiscountId = d.Id
                        )
                        OR EXISTS (
                            SELECT 1
                            FROM [engagement].[DiscountCustomers] AS dc
                            WHERE dc.DiscountId = d.Id
                              AND dc.CustomerId = @CustomerId
                        )
                  )
                """);
        }

        if (publicAudienceOnly)
        {
            // Public discovery may only see schemes with no customer, customer-group,
            // or store-group restriction. Detail rows are not loaded for the rest.
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = d.Id)
                  AND NOT EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = d.Id)
                """);
        }

        sql.AppendLine("ORDER BY d.Priority DESC, d.Id ASC;");
        return sql.ToString();
    }

    /// <summary>Legacy correlated EXISTS form kept only for differential tests.</summary>
    internal const string LegacyCandidateSql =
        """
        SELECT d.Id
        FROM [engagement].Discounts AS d
        WHERE d.IsActive = 1
          AND (@ExcludeRequiresCode = 0 OR d.RequiresCode = 0)
          AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
          AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now)
          AND (@HasProductScope = 0
               OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountProducts AS t WHERE t.DiscountId = d.Id)
               OR EXISTS (SELECT 1 FROM [engagement].DiscountProducts AS t
                          WHERE t.DiscountId = d.Id
                            AND t.ProductId IN (SELECT Id FROM OPENJSON(@ProductIdsJson) WITH (Id uniqueidentifier '$'))))
          AND (@HasCategoryScope = 0
               OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountCatalogCategories AS t WHERE t.DiscountId = d.Id)
               OR EXISTS (SELECT 1 FROM [engagement].DiscountCatalogCategories AS t
                          WHERE t.DiscountId = d.Id
                            AND t.CategoryId IN (SELECT Id FROM OPENJSON(@CategoryIdsJson) WITH (Id uniqueidentifier '$'))))
          AND (@FilterAudienceCategories = 0
               OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = d.Id)
               OR EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories AS t
                          WHERE t.DiscountId = d.Id
                            AND t.CustomerCategoryId IN (SELECT Id FROM OPENJSON(@CustomerCategoryIdsJson) WITH (Id uniqueidentifier '$'))))
          AND (@FilterAudienceCategories = 0
               OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = d.Id)
               OR EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories AS t
                          WHERE t.DiscountId = d.Id
                            AND t.StoreCategoryId IN (SELECT Id FROM OPENJSON(@StoreCategoryIdsJson) WITH (Id uniqueidentifier '$'))))
          AND (@HasVendorScope = 0
               OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountVendors AS t WHERE t.DiscountId = d.Id)
               OR EXISTS (SELECT 1 FROM [engagement].DiscountVendors AS t
                          WHERE t.DiscountId = d.Id
                            AND t.VendorId IN (SELECT Id FROM OPENJSON(@VendorIdsJson) WITH (Id uniqueidentifier '$'))))
          AND (
               NOT EXISTS (SELECT 1 FROM [engagement].DiscountCustomers AS t WHERE t.DiscountId = d.Id)
               OR (@HasCustomer = 1 AND EXISTS (
                    SELECT 1 FROM [engagement].DiscountCustomers AS t
                    WHERE t.DiscountId = d.Id AND t.CustomerId = @CustomerId)))
        ORDER BY d.Priority DESC, d.Id ASC;
        """;

    private static string IdCte(string name, string parameter) =>
        $"""
        {name} AS (
            SELECT DISTINCT Id FROM OPENJSON({parameter}) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL
        )
        """;

    private static string MatchCte(string matchTable, string sourceTable, string column, string inputTable) =>
        $"""
        {matchTable} AS (
            SELECT t.DiscountId AS Id,
                   MAX(CASE WHEN z.Id IS NOT NULL THEN 1 ELSE 0 END) AS Hit
            FROM [engagement].[{sourceTable}] AS t
            LEFT JOIN {inputTable} AS z ON z.Id = t.[{column}]
            GROUP BY t.DiscountId
        )
        """;
}