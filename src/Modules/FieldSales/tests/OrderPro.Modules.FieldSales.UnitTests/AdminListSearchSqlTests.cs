using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;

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
        Assert.Contains(nameof(GetSalesLinesQuery.VendorBranchId), PropertyNames<GetSalesLinesQuery>());
        Assert.Contains(nameof(GetSalesLinesQuery.IsActive), PropertyNames<GetSalesLinesQuery>());
        Assert.Contains(nameof(GetSalesRoutesQuery.SearchTerm), PropertyNames<GetSalesRoutesQuery>());
        Assert.Contains(nameof(GetVerificationPoliciesQuery.SearchTerm), PropertyNames<GetVerificationPoliciesQuery>());
        Assert.Contains(nameof(GetVisitorProfilesQuery.SearchTerm), PropertyNames<GetVisitorProfilesQuery>());
        Assert.Contains(nameof(GetRouteStoresQuery.SearchTerm), PropertyNames<GetRouteStoresQuery>());
        Assert.Contains(nameof(GetRouteSchedulesQuery.SearchTerm), PropertyNames<GetRouteSchedulesQuery>());
        Assert.Contains(nameof(GetAdminVisitsQuery.SearchTerm), PropertyNames<GetAdminVisitsQuery>());
        Assert.Contains(nameof(GetSalesLineProductsQuery.SearchTerm), PropertyNames<GetSalesLineProductsQuery>());
    }

    [Fact]
    public void Sales_lines_search_matches_name_code_and_id_with_shared_count()
    {
        string source = Source("SalesLines", "Queries", "GetSalesLines", "GetSalesLinesQueryHandler.cs");
        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(l.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(l.Code) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY l.Code, l.Id", source, StringComparison.Ordinal);
        Assert.Contains("@VendorBranchId IS NULL OR l.VendorBranchId = @VendorBranchId", source, StringComparison.Ordinal);
        Assert.Contains("@IsActive IS NULL OR l.IsActive = @IsActive", source, StringComparison.Ordinal);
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

    [Fact]
    public void Route_stores_search_filters_composed_names_and_keeps_route_filter()
    {
        string source = Source("RouteStores", "Queries", "GetRouteStores", "GetRouteStoresQueryHandler.cs");
        Assert.Contains("WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("item.Route.Name", source, StringComparison.Ordinal);
        Assert.Contains("item.Store.Name", source, StringComparison.Ordinal);
        Assert.Contains("item.Customer.Name", source, StringComparison.Ordinal);
        Assert.Contains("item.Id.ToString()", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Schedules_search_keeps_week_filters_and_matches_route_and_visitor()
    {
        string source = Source("RouteSchedules", "Queries", "GetRouteSchedules", "GetRouteSchedulesQueryHandler.cs");
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@weekStart IS NULL OR s.EndDate IS NULL OR s.EndDate >= @weekStart", source, StringComparison.Ordinal);
        Assert.Contains("@weekEnd IS NULL OR s.StartDate IS NULL OR s.StartDate <= @weekEnd", source, StringComparison.Ordinal);
        Assert.Contains("r.Name LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND p.UserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.Weekday, s.RouteId, s.VisitorId", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Admin_visits_search_uses_public_api_ids_before_paging()
    {
        string source = Source("Visits", "Queries", "GetAdminVisits", "GetAdminVisitsQueryHandler.cs");
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@Day IS NULL OR v.VisitDate = @Day", source, StringComparison.Ordinal);
        Assert.Contains("@VisitorId IS NULL OR v.VisitorId = @VisitorId", source, StringComparison.Ordinal);
        Assert.Contains("@RouteId IS NULL OR v.RouteId = @RouteId", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR v.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("v.Status LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("v.Outcome LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(r.Name, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND v.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("@HasStoreMatch = 1 AND v.StoreId IN @StoreIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {filters}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Visitor_routes_plans_and_locations_search_with_existing_scope()
    {
        Assert.Contains(nameof(GetVisitorSalesRoutesQuery.SearchTerm), PropertyNames<GetVisitorSalesRoutesQuery>());
        Assert.Contains(nameof(GetWeeklyPlansQuery.SearchTerm), PropertyNames<GetWeeklyPlansQuery>());
        Assert.Contains(nameof(GetLiveVisitorLocationsQuery.SearchTerm), PropertyNames<GetLiveVisitorLocationsQuery>());

        string routes = Source("SalesRoutes", "Queries", "GetVisitorSales", "GetVisitorSalesRoutesQueryHandler.cs");
        string plans = Source("Visits", "Queries", "GetWeeklyPlans", "GetWeeklyPlansQueryHandler.cs");
        string locations = Source("Visitors", "Queries", "GetLiveLocations", "GetLiveVisitorLocationsQueryHandler.cs");

        Assert.Contains("v.VisitorId = @VisitorId AND r.IsActive = 1", routes, StringComparison.Ordinal);
        Assert.Contains("LOWER(r.Name) LIKE N'%' + LOWER(@Search) + N'%'", routes, StringComparison.Ordinal);
        Assert.Contains("LOWER(r.Code) LIKE N'%' + LOWER(@Search) + N'%'", routes, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", routes, StringComparison.Ordinal);

        Assert.Contains("v.VisitDate >= @From", plans, StringComparison.Ordinal);
        Assert.Contains("visit.StoreName.Contains(term", plans, StringComparison.Ordinal);
        Assert.Contains("visits.Count - done", plans, StringComparison.Ordinal);

        Assert.Contains("v.IsActive = 1", locations, StringComparison.Ordinal);
        Assert.Contains("LOWER(v.Code) LIKE N'%' + LOWER(@Search) + N'%'", locations, StringComparison.Ordinal);
        Assert.Contains("@OnlineAfterUtc", locations, StringComparison.Ordinal);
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
                string handler = File.ReadAllText(candidate);
                string method = relativeParts[^1].Replace("QueryHandler.cs", "Async", StringComparison.Ordinal);
                string infrastructure = Path.Combine(dir.FullName, "src", "Modules", "FieldSales", "src",
                    "OrderPro.Modules.FieldSales.Infrastructure");
                string repository = Assert.Single(Directory.GetFiles(infrastructure, "*QueryRepository." + method + ".cs",
                    SearchOption.AllDirectories));
                Assert.Contains("." + method + "(", handler, StringComparison.Ordinal);
                Assert.DoesNotContain("CommandDefinition", handler, StringComparison.Ordinal);
                return handler + Environment.NewLine + File.ReadAllText(repository);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
