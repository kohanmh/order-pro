using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.SalesLines;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 10, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Sales_lines_routes_policies_and_profiles_expose_SearchTerm()
    {
        Assert.Contains(nameof(GetSalesLinesQuery.SearchTerm), PropertyNames<GetSalesLinesQuery>());
        Assert.Contains(nameof(GetSalesRoutesQuery.SearchTerm), PropertyNames<GetSalesRoutesQuery>());
        Assert.Contains(nameof(GetVerificationPoliciesQuery.SearchTerm), PropertyNames<GetVerificationPoliciesQuery>());
        Assert.Contains(nameof(GetVisitorProfilesQuery.SearchTerm), PropertyNames<GetVisitorProfilesQuery>());
    }

    [Fact]
    public void Sales_lines_search_matches_name_code_and_id_with_shared_count()
    {
        string source = Source("SalesLines", "GetSalesLinesQueryHandler.cs");
        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(l.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(l.Code) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY l.Code, l.Id", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Routes_search_includes_displayed_policy_name()
    {
        string source = Source("SalesRoutes", "Queries", "GetSalesRoutes", "GetSalesRoutesQueryHandler.cs");
        Assert.Contains("ISNULL(policy.Name, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("r.Name LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY r.Code", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Policies_search_filters_name_without_changing_empty_list_shape()
    {
        string source = Source(
            "VerificationPolicy",
            "Queries",
            "GetVerificationPolicies",
            "GetVerificationPoliciesQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(p.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.IsDefault DESC, p.Name", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Profiles_search_includes_user_name_ids_and_existing_filters()
    {
        string source = Source("Visitors", "Queries", "GetVisitorProfiles", "GetVisitorProfilesQueryHandler.cs");
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND p.UserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("p.Code LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(supervisor.Code, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(line.Name, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.Code", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "FieldSales", "src", "OrderPro.Modules.FieldSales.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
