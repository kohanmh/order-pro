using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountSchemeScopeSqlTests
{
    private static string LoaderSource() => ReadSource("DiscountSchemeLoader.cs");

    private static string CandidateSqlSource() => ReadSource("DiscountCandidateSql.cs");

    private static string ReadSource(string fileName)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Engagement",
                "src",
                "OrderPro.Modules.Engagement.Application",
                "Abstractions",
                "Discounts",
                fileName);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{fileName} not found from test output directory.");
    }

    [Fact]
    public void Scope_prefilter_covers_every_targeting_dimension()
    {
        string source = LoaderSource() + CandidateSqlSource();

        Assert.Contains("LoadScopedCandidateIdsAsync", source);
        Assert.Contains("DiscountProducts", source);
        Assert.Contains("DiscountCatalogCategories", source);
        Assert.Contains("DiscountCustomers", source);
        Assert.Contains("DiscountCustomerCategories", source);
        Assert.Contains("DiscountStoreCategories", source);
        Assert.Contains("DiscountVendors", source);
    }

    [Fact]
    public void Scope_prefilter_keeps_unrestricted_discounts()
    {
        string sql = CandidateSqlSource();

        Assert.Contains("Hit = 0", sql);
        Assert.Contains("GROUP BY t.DiscountId", sql);
        Assert.DoesNotContain("FROM [engagement].[DiscountCustomers] AS t", sql);
        Assert.Contains("DiscountVendors", sql);
    }

    [Fact]
    public void Candidate_query_filters_customer_lists_and_keeps_public_schemes()
    {
        string sql = DiscountCandidateSql.Build(
            hasProductScope: true,
            hasCategoryScope: true,
            filterAudienceCategories: true,
            hasVendorScope: true);

        Assert.Contains("OPENJSON(@ProductIdsJson)", sql);
        Assert.DoesNotContain("@mCustomer ", sql);
        Assert.DoesNotContain("INSERT INTO @mCustomer\r\n", sql);
        Assert.DoesNotContain("INSERT INTO @mCustomer\n", sql);
        Assert.DoesNotContain("FROM [engagement].[DiscountCustomers]", sql);
        Assert.DoesNotContain("AudienceScanGate", LoaderSource());
        Assert.Contains("FROM [engagement].DiscountCustomers AS dc", LoaderSource());
        Assert.Contains("WHERE dc.DiscountId IN @Ids", LoaderSource());
        Assert.Contains("dc.CustomerId = @CustomerId", LoaderSource());
        Assert.Contains("GROUP BY dc.DiscountId", LoaderSource());
        Assert.Contains("HasCustomer = customerId == Guid.Empty ? 0 : 1", LoaderSource());
        Assert.DoesNotContain("SELECT dc.CustomerId", LoaderSource());
        Assert.DoesNotContain("FROM [engagement].DiscountCustomers AS dc;", LoaderSource());
        Assert.DoesNotContain("IX_DiscountCustomers_", LoaderSource());
    }

    [Fact]
    public void Running_scheme_rows_are_loaded_in_parameter_safe_batches()
    {
        string source = LoaderSource();

        Assert.DoesNotContain("new { Ids = candidateIds }", source);
        Assert.Contains("offset < candidateIds.Length; offset += InClauseBatchSize", source);
        Assert.Contains("new { Ids = batch }", source);
        Assert.Contains("internal const int InClauseBatchSize = 2000;", source);
        Assert.Contains("internal const int SqlServerMaxParameters = 2100;", source);
        Assert.True(
            DiscountSchemeLoader.InClauseBatchSize + DiscountSchemeLoader.InClauseReservedParameters
            <= DiscountSchemeLoader.SqlServerMaxParameters);
        Assert.Contains("OrderByDescending(row => row.Priority)", source);
        Assert.DoesNotContain("Take(2000)", source);
    }

    [Fact]
    public void Public_candidate_query_excludes_targeted_audience_before_detail_load()
    {
        string sql = DiscountCandidateSql.Build(
            hasProductScope: false,
            hasCategoryScope: false,
            filterAudienceCategories: false,
            hasVendorScope: false,
            publicAudienceOnly: true);

        Assert.Contains("FROM [engagement].DiscountCustomers AS t WHERE t.DiscountId = d.Id", sql);
        Assert.Contains("FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = d.Id", sql);
        Assert.Contains("FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = d.Id", sql);
        Assert.DoesNotContain("FROM [engagement].[DiscountCustomers]", sql);
    }
}
