using System.Globalization;
using System.Text;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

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
        var sql = new StringBuilder();
        sql.AppendLine("SET NOCOUNT ON;");
        AppendIdTable(sql, "@tmpProduct");
        AppendIdTable(sql, "@tmpCategory");
        AppendIdTable(sql, "@tmpCustomerCategory");
        AppendIdTable(sql, "@tmpStoreCategory");
        AppendIdTable(sql, "@tmpVendor");
        sql.AppendLine(
            """
            INSERT INTO @tmpProduct (Id)
            SELECT DISTINCT Id FROM OPENJSON(@ProductIdsJson) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL;
            INSERT INTO @tmpCategory (Id)
            SELECT DISTINCT Id FROM OPENJSON(@CategoryIdsJson) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL;
            INSERT INTO @tmpCustomerCategory (Id)
            SELECT DISTINCT Id FROM OPENJSON(@CustomerCategoryIdsJson) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL;
            INSERT INTO @tmpStoreCategory (Id)
            SELECT DISTINCT Id FROM OPENJSON(@StoreCategoryIdsJson) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL;
            INSERT INTO @tmpVendor (Id)
            SELECT DISTINCT Id FROM OPENJSON(@VendorIdsJson) WITH (Id uniqueidentifier '$') WHERE Id IS NOT NULL;
            """);

        if (hasProductScope)
        {
            AppendMatchTable(sql, "@mProduct", "DiscountProducts", "ProductId", "@tmpProduct");
        }

        if (hasCategoryScope)
        {
            AppendMatchTable(sql, "@mCategory", "DiscountCatalogCategories", "CategoryId", "@tmpCategory");
        }

        if (filterAudienceCategories)
        {
            AppendMatchTable(sql, "@mCustomerCategory", "DiscountCustomerCategories", "CustomerCategoryId", "@tmpCustomerCategory");
            AppendMatchTable(sql, "@mStoreCategory", "DiscountStoreCategories", "StoreCategoryId", "@tmpStoreCategory");
        }

        if (hasVendorScope)
        {
            AppendMatchTable(sql, "@mVendor", "DiscountVendors", "VendorId", "@tmpVendor");
        }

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
                                INNER JOIN @tmpProduct AS rp ON rp.Id = tp.ProductId
                                WHERE t.DiscountId = d.Id
                            )
                        )
                        OR (
                            d.Category <> N'Volume'
                            AND NOT EXISTS (SELECT 1 FROM @mProduct AS m WHERE m.Id = d.Id AND m.Hit = 0)
                        )
                  )
                """);
        }

        if (hasCategoryScope)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM @mCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                """);
        }

        if (filterAudienceCategories)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM @mCustomerCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                  AND NOT EXISTS (SELECT 1 FROM @mStoreCategory AS m WHERE m.Id = d.Id AND m.Hit = 0)
                """);
        }

        if (hasVendorScope)
        {
            sql.AppendLine(
                """
                  AND NOT EXISTS (SELECT 1 FROM @mVendor AS m WHERE m.Id = d.Id AND m.Hit = 0)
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

    private static void AppendIdTable(StringBuilder sql, string name) =>
        sql.AppendLine(
            CultureInfo.InvariantCulture,
            $"""
            DECLARE {name} TABLE (Id uniqueidentifier NOT NULL PRIMARY KEY);
            """);

    private static void AppendMatchTable(
        StringBuilder sql,
        string matchTable,
        string sourceTable,
        string column,
        string inputTable)
    {
        sql.AppendLine(
            CultureInfo.InvariantCulture,
            $"""
            DECLARE {matchTable} TABLE (Id uniqueidentifier NOT NULL PRIMARY KEY, Hit int NOT NULL);
            INSERT INTO {matchTable} (Id, Hit)
            SELECT t.DiscountId,
                   MAX(CASE WHEN z.Id IS NOT NULL THEN 1 ELSE 0 END)
            FROM [engagement].[{sourceTable}] AS t
            LEFT JOIN {inputTable} AS z ON z.Id = t.[{column}]
            GROUP BY t.DiscountId;
            """);
    }
}
