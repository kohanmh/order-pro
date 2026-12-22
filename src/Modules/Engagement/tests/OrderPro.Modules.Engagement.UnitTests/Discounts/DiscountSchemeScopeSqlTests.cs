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
        Assert.Contains("FROM [engagement].[DiscountCustomers] AS t", sql);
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
        Assert.Contains("@HasCustomer = 1 AND t.CustomerId = @CustomerId", sql);
        Assert.Contains("FROM @mCustomer AS m WHERE m.Id = d.Id AND m.Hit = 0", sql);
        Assert.Contains("INNER JOIN [engagement].[Discounts] AS running", sql);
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
    }
}
