using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Queries;

internal sealed class DiscountAdminQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IDiscountAdminQueryRepository
{
    private static readonly QueryResultSet<DiscountAdminDetailReadData> DetailMapping =
        QueryResultSet.Read<DiscountAdminDetailDataRow>()
            .Then(QueryResultSet.Read<DiscountAdminProductRow>())
            .Then(QueryResultSet.Read<DiscountAdminIdRow>())
            .Then(QueryResultSet.Read<DiscountAdminIdRow>())
            .Then(QueryResultSet.Read<DiscountAdminIdRow>())
            .Then(QueryResultSet.Read<DiscountAdminIdRow>())
            .Then(QueryResultSet.Read<DiscountAdminIdRow>())
            .Then(QueryResultSet.Read<DiscountAdminTierRow>())
            .Then(QueryResultSet.Read<DiscountAdminGiftOptionRow>())
            .Then(QueryResultSet.Read<DiscountAdminGiftItemRow>())
            .Then(QueryResultSet.Read<DiscountAdminTierProductRow>())
            .Select(sets =>
            {
                ((((((((((IReadOnlyList<DiscountAdminDetailDataRow> headers, IReadOnlyList<DiscountAdminProductRow> products), IReadOnlyList<DiscountAdminIdRow> categories), IReadOnlyList<DiscountAdminIdRow> customers), IReadOnlyList<DiscountAdminIdRow> customerCategories), IReadOnlyList<DiscountAdminIdRow> storeCategories), IReadOnlyList<DiscountAdminIdRow> vendors), IReadOnlyList<DiscountAdminTierRow> tiers), IReadOnlyList<DiscountAdminGiftOptionRow> options), IReadOnlyList<DiscountAdminGiftItemRow> items), IReadOnlyList<DiscountAdminTierProductRow> tierProducts) = sets;
                return new DiscountAdminDetailReadData(headers.SingleOrDefault(), products,
                    categories.Select(row => row.Id).ToArray(), customers.Select(row => row.Id).ToArray(),
                    customerCategories.Select(row => row.Id).ToArray(), storeCategories.Select(row => row.Id).ToArray(),
                    vendors.Select(row => row.Id).ToArray(), tiers, options, items, tierProducts);
            });


    public Task<DiscountAdminDetailReadData> GetDetailAsync(Guid id, string? category, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.MinimumQuantity,
                   d.IsExclusive, d.RequiresCode, d.Priority, d.UsageLimit,
                   d.MaximumDiscountedQuantity, d.QuantityUnit, d.PaymentMethodId,
                   d.StartsAtUtc, d.EndsAtUtc, d.IsActive, d.RowVersion, d.ComboRulesJson,
                   d.ImagePath
            FROM [engagement].Discounts AS d
            WHERE d.Id = @Id AND (@Category IS NULL OR d.Category = @Category);

            SELECT p.ProductId AS Id, p.Quantity
            FROM [engagement].DiscountProducts AS p WHERE p.DiscountId = @Id;

            SELECT t.CategoryId AS Id
            FROM [engagement].DiscountCatalogCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerId AS Id
            FROM [engagement].DiscountCustomers AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerCategoryId AS Id
            FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.StoreCategoryId AS Id
            FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.VendorId AS Id
            FROM [engagement].DiscountVendors AS t WHERE t.DiscountId = @Id;

            SELECT t.Id, t.ThresholdFrom AS MinQuantity, t.ThresholdTo AS MaxQuantity,
                   t.RewardKind, t.PercentValue AS [Percent], t.FixedAmount,
                   t.TierOrder, t.CalculationBasis
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId = @Id
            ORDER BY t.TierOrder, t.Id;

            SELECT o.Id, o.TierId, o.SortOrder, o.Title
            FROM [engagement].DiscountTierGiftOptions AS o
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId = @Id
            ORDER BY o.SortOrder, o.Id;

            SELECT i.OptionId, i.ProductId AS Id, i.Quantity, i.Unit
            FROM [engagement].DiscountTierGiftOptionItems AS i
            INNER JOIN [engagement].DiscountTierGiftOptions AS o ON o.Id = i.OptionId
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId = @Id
            ORDER BY i.Id;

            SELECT p.DiscountTierId, p.ProductId AS Id
            FROM [engagement].DiscountTierProducts AS p
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = p.DiscountTierId
            WHERE t.DiscountId = @Id
            ORDER BY p.DiscountTierId, p.ProductId;
            """;


        return executor.QueryBatchAsync(QueryConsistency.Strong, "engagement.Discount.Detail", sql, new { Id = id, Category = category }, DetailMapping, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<GetAdminDiscountsDataRow> Items)> GetPageAsync(
        string term, string? category, bool? isActive, DateTime? activeFromUtc, DateTime? activeToUtc, Guid? vendorId,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        // A scheme with no vendor row applies to every vendor, so a vendor filter keeps it.
        const string filterSql =
            """
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
                AND (@IsActive IS NULL OR d.IsActive = @IsActive)
                AND (@ActiveFromUtc IS NULL OR d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @ActiveFromUtc)
                AND (@ActiveToUtc IS NULL OR d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @ActiveToUtc)
                AND (@VendorId IS NULL
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id)
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id AND v.VendorId = @VendorId))
            """;


        const string dataSql =
            """
            SELECT
                d.Id,
                d.Name,
                d.Code,
                d.Category,
                d.ValueKind,
                d.Value,
                d.IsActive,
                d.IsExclusive,
                d.StartsAtUtc,
                d.EndsAtUtc,
                d.RowVersion
            """;


        string batch =
            $"""
            SELECT COUNT(*) {filterSql};
            {dataSql}
            {filterSql}
            ORDER BY d.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryPageAsync<GetAdminDiscountsDataRow>(QueryConsistency.Eventual, "engagement.Discount.Page", batch,
            new { Search = term, Category = category, IsActive = isActive, ActiveFromUtc = activeFromUtc,
                ActiveToUtc = activeToUtc, VendorId = vendorId, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }
}