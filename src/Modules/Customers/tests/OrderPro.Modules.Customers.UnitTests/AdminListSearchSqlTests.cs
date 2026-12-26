using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

namespace OrderPro.Modules.Customers.UnitTests;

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
    public void Customer_store_credit_and_geo_lists_expose_SearchTerm()
    {
        Assert.Contains(nameof(GetCustomerStoresQuery.SearchTerm), PropertyNames<GetCustomerStoresQuery>());
        Assert.Contains(nameof(GetCustomerCreditLedgerQuery.SearchTerm), PropertyNames<GetCustomerCreditLedgerQuery>());
        Assert.Contains(nameof(GetCustomersQuery.SearchTerm), PropertyNames<GetCustomersQuery>());
        Assert.Contains(nameof(GetAdminStoreVendorBranchesQuery.SearchTerm), PropertyNames<GetAdminStoreVendorBranchesQuery>());
        Assert.Contains(nameof(GetProvincesQuery.SearchTerm), PropertyNames<GetProvincesQuery>());
        Assert.Contains(nameof(GetCitiesQuery.SearchTerm), PropertyNames<GetCitiesQuery>());
    }

    [Fact]
    public void Customer_stores_search_keeps_customer_scope_and_displayed_fields()
    {
        string source = Source("Customers", "Queries", "GetCustomerStores", "GetCustomerStoresQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("WHERE CustomerId = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(Code) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(Phone) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_ledger_search_keeps_order_number_filter_and_shared_count()
    {
        string source = Source("Customers", "Queries", "GetCustomerCreditLedger", "GetCustomerCreditLedgerQueryHandler.cs");
        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("@OrderNumber IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.ChangeType LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.Description LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.IdempotencyKey LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("@ChangeType IS NULL OR l.ChangeType = @ChangeType", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Customers_list_searches_code_as_substring()
    {
        string source = Source("Customers", "Queries", "GetCustomers", "GetCustomersQueryHandler.cs");
        Assert.Contains("LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("c.NationalCode = @Search", source, StringComparison.Ordinal);
        Assert.Contains("c.EconomicCode = @Search", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Store_vendor_branches_search_vendor_names_before_paging()
    {
        string source = Source(
            "Stores",
            "Queries",
            "GetAdminStoreVendorBranches",
            "GetAdminStoreVendorBranchesQueryHandler.cs");
        Assert.Contains("SearchVendorBranchIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("GetVendorsAsync(cancellationToken)", source, StringComparison.Ordinal);
        Assert.Contains("@HasBranchMatch = 1 AND svb.VendorBranchId IN @BranchIds", source, StringComparison.Ordinal);
        Assert.Contains("@HasVendorMatch = 1 AND svb.VendorId IN @VendorIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Provinces_search_includes_nested_country_name_and_id()
    {
        string source = Source("Provinces", "Queries", "GetProvinces", "GetProvincesQueryHandler.cs");
        Assert.Contains("LOWER(ISNULL(c.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Cities_search_includes_nested_province_name_and_id()
    {
        string source = Source("Cities", "Queries", "GetCities", "GetCitiesQueryHandler.cs");
        Assert.Contains("LOWER(ISNULL(p.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
