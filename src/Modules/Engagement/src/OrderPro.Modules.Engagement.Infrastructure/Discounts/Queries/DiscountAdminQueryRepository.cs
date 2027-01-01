using System.Text.Json;
using OrderPro.Modules.Customers.PublicApi;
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
                   d.MaximumDiscountedQuantity, d.PaymentMethodId,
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

            SELECT t.Id, t.MinQuantity, t.MaxQuantity,
                   t.RewardKind, t.PercentValue AS [Percent], t.FixedAmount,
                   t.TierOrder, t.MinCartons, t.MaxCartons, t.MinAmount, t.MaxAmount,
                   t.RewardScope, t.MinDistinctProducts, t.MaxDistinctProducts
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

            SELECT p.DiscountTierId, p.ProductId AS Id, p.MinQuantity, p.MaxQuantity, p.IsRequired
            FROM [engagement].DiscountTierProducts AS p
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = p.DiscountTierId
            WHERE t.DiscountId = @Id
            ORDER BY p.DiscountTierId, p.ProductId;
            """;


        return executor.QueryBatchAsync(QueryConsistency.Strong, "engagement.Discount.Detail", sql, new { Id = id, Category = category }, DetailMapping, cancellationToken);
    }

        // A scheme with no vendor row applies to every vendor, so a vendor filter keeps it.
    private const string StatusSql = """
            CASE WHEN d.IsActive = 0 THEN 'inactive'
                 WHEN d.EndsAtUtc < @Now THEN 'ended'
                 WHEN d.StartsAtUtc > @Now THEN 'scheduled'
                 ELSE 'running' END
            """;
    private const string FilterSql =
            $"""
            FROM [engagement].Discounts AS d
            CROSS APPLY (SELECT {StatusSql} AS PlanStatus) st
            WHERE (@PlanStatus IS NULL OR st.PlanStatus = @PlanStatus)
                AND (@Search IS NULL OR @Search = ''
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

    private static object Args(DiscountAdminPageFilter filter, int page, int pageSize, Guid[]? matchIds) => new
    {
        filter.Search, filter.Category, filter.IsActive, filter.ActiveFromUtc, filter.ActiveToUtc,
        filter.VendorId, filter.Now, filter.PlanStatus, Offset = (page - 1) * pageSize, PageSize = pageSize,
        Matches = JsonSerializer.Serialize(matchIds)
    };

    public async Task<Guid[]> GetCandidateIdsAsync(DiscountAdminPageFilter filter, CancellationToken cancellationToken) =>
        (await executor.QueryAsync<Guid>(QueryConsistency.Strong, "engagement.Discount.CandidateIds",
            $"SELECT d.Id {FilterSql}", Args(filter, 1, 1, null), cancellationToken)).ToArray();

    public async Task<bool> IsVolumeAsync(Guid id, CancellationToken cancellationToken) =>
        await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "engagement.Discount.IsVolume",
            "SELECT COUNT(*) FROM [engagement].Discounts WHERE Id = @Id AND Category = 'Volume'", new { Id = id }, cancellationToken) > 0;

    public Task<(int TotalCount, IReadOnlyList<GetAdminDiscountsDataRow> Items)> GetPageAsync(
        string term, string? category, bool? isActive, DateTime? activeFromUtc, DateTime? activeToUtc, Guid? vendorId,
        int page, int pageSize, CancellationToken cancellationToken) =>
        GetPageAsync(new DiscountAdminPageFilter(term, category, isActive, activeFromUtc, activeToUtc, vendorId,
            DateTime.UtcNow, null, null, null), page, pageSize, null, cancellationToken);

    public Task<(int TotalCount, IReadOnlyList<GetAdminDiscountsDataRow> Items)> GetPageAsync(
        DiscountAdminPageFilter filter, int page, int pageSize, Guid[]? matchIds, CancellationToken cancellationToken)
    {
        string filterSql = FilterSql + (matchIds is null ? "" : " AND d.Id IN (SELECT Id FROM OPENJSON(@Matches) WITH (Id uniqueidentifier '$'))");
        string order = filter.SortBy switch
        {
            "name" => "d.Name",
            "startsAtUtc" => "d.StartsAtUtc",
            "endsAtUtc" => "d.EndsAtUtc",
            _ => "d.CreatedAtUtc"
        };
        string direction = filter.SortDirection == "asc" ? "ASC" : "DESC";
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
                d.RowVersion, st.PlanStatus
            """;
        string batch = $"""
            SELECT COUNT(*) {filterSql};
            {dataSql}
            {filterSql}
            ORDER BY {order} {direction}, d.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryPageAsync<GetAdminDiscountsDataRow>(QueryConsistency.Eventual,
            "engagement.Discount.Page", batch, Args(filter, page, pageSize, matchIds), cancellationToken);
    }
    private sealed record SummaryRow(Guid Id, Guid? VendorId, bool IsPublic);

    public async Task<DiscountAdminScopeSummary[]> LoadSummariesAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.Id, v.VendorId, CAST(CASE WHEN
                EXISTS (SELECT 1 FROM [engagement].DiscountCustomers c WHERE c.DiscountId = d.Id)
                OR EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories g WHERE g.DiscountId = d.Id)
                OR EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories s WHERE s.DiscountId = d.Id)
                THEN 0 ELSE 1 END AS bit) AS IsPublic
            FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            LEFT JOIN [engagement].DiscountVendors v ON v.DiscountId = d.Id;
            """;
        IEnumerable<SummaryRow> rows = await executor.QueryAsync<SummaryRow>(QueryConsistency.Strong, "engagement.Discount.Summaries",
            sql, new { Ids = JsonSerializer.Serialize(ids) }, cancellationToken);
        return rows.GroupBy(x => x.Id).Select(group => new DiscountAdminScopeSummary(
            group.Key,
            group.Select(x => x.VendorId).OfType<Guid>().Distinct().ToArray(),
            group.First().IsPublic)).ToArray();
    }

    public async Task<DiscountScope[]> LoadScopesAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.Id, v.VendorId AS Target, 'v' AS Kind
            FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            LEFT JOIN [engagement].DiscountVendors v ON v.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, c.CustomerId, 'c' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountCustomers c ON c.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, g.CustomerCategoryId, 'g' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountCustomerCategories g ON g.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, s.StoreCategoryId, 's' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountStoreCategories s ON s.DiscountId = d.Id;
            """;
        IEnumerable<ScopeRow> rows = await executor.QueryAsync<ScopeRow>(QueryConsistency.Strong, "engagement.Discount.Scopes",
            sql, new { Ids = JsonSerializer.Serialize(ids) }, cancellationToken);
        return rows.GroupBy(x => x.Id).Select(group =>
        {
            Guid[] Read(string kind) => group.Where(x => x.Kind == kind && x.Target.HasValue)
                .Select(x => x.Target.GetValueOrDefault()).Distinct().ToArray();
            return new DiscountScope(group.Key, Read("v"), Read("c"), Read("g"), Read("s"));
        }).ToArray();
    }

    private sealed record ScopeRow(Guid Id, Guid? Target, string Kind);
}